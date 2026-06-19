using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PresupuestoElectrico;

internal sealed class ProjectLifecycleService
{
    private readonly MainForm _shell;

    internal ProjectLifecycleService(MainForm shell) => _shell = shell;

    internal string UserDisplayName()
    {
        return string.IsNullOrWhiteSpace(_shell.ShellState.CurrentUserName)
            ? Environment.UserName
            : _shell.ShellState.CurrentUserName.Trim();
    }

    internal string UserRole()
    {
        return string.IsNullOrWhiteSpace(_shell.ShellState.CurrentUserRole)
            ? "Usuario"
            : _shell.ShellState.CurrentUserRole.Trim();
    }

    internal string ProjectTitle()
    {
        return string.IsNullOrWhiteSpace(_shell.ShellState.CurrentProjectName)
            ? "Proyecto sin nombre"
            : _shell.ShellState.CurrentProjectName.Trim();
    }

    internal void RefreshChrome()
    {
        try
        {
            _shell.ShellLayout.UpdateCustomTitleBarState();
            _shell.ShellNavigation.BuildPageHeader();
            _shell.ShellNavigation.BuildSidebar();
            _shell.ShellLayout.Status.Text = $"Listo · Proyecto {ProjectTitle()} · Moneda {_shell.ShellOps.ProjectCurrencyLabel()}";
        }
        catch (Exception ex)
        {
            _shell.ShellPresentation.ReportHandledException(ex, "Actualizar encabezado y navegación", showUser: false);
        }
    }

    internal void NavigateAfterProjectLoad()
    {
        string target = _shell.ShellState.ItemizadoCount > 0 ? "Cubicacion" : "Dashboard";
        _shell.ShellNavigation.NavigationNavigateTo(target);
        _shell.ShellNavigation.ClearWorkspaceControls();
        _shell.ShellLayout.UpdateCustomTitleBarState();
        _shell.ShellNavigation.BuildPageHeader();
        _shell.ShellNavigation.BuildSidebar();
        if (target == "Cubicacion")
            _shell.ShellNavigation.RenderPage(NavigationPage.Cubicacion);
        else
            _shell.ShellNavigation.RenderPage(NavigationPage.Dashboard);
    }

    internal ProjectFileData CreateProjectSnapshot()
    {
        _shell.ShellState.ProjectModifiedAt = DateTime.Now;
        _shell.ShellOps.EnsureBudgetStatusHistoryInitialized();
        return _shell.ShellState.Session.CreateSnapshot();
    }

    internal void ApplyProjectSnapshot(ProjectFileData data)
    {
        var session = _shell.ShellState.Session;
        session.ApplySnapshot(data, markDirty: false);

        if (!string.IsNullOrWhiteSpace(session.ActiveVersionId)
            && !_shell.ShellState.BudgetVersions.Any(v => v.Id == session.ActiveVersionId))
            session.ActiveVersionId = _shell.ShellState.BudgetVersions.FirstOrDefault()?.Id ?? "";

        _shell.ShellState.CurrentItemId = _shell.ShellState.FirstNonTitleItemId();
        _shell.ShellNavigation.ResetCubicacionPaging();
        _shell.ShellOps.InvalidateMaterialSearchIndex();
        _shell.ShellOps.InvalidateBudgetCalculationCache("cargar proyecto");
    }

    internal JsonSerializerOptions ProjectJsonOptions()
    {
        return new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNameCaseInsensitive = true
        };
    }

    internal async void SaveProjectWithDialog(bool saveAs)
    {
        try
        {
            _shell.ShellLayout.SaveCurrentUiStateSafe();

            string previousAutoSavePath = _shell.ShellPersistence.GetCurrentAutoSavePath();
            string path = _shell.ShellState.CurrentProjectPath;
            bool needDialog = saveAs || string.IsNullOrWhiteSpace(path) || !File.Exists(path);
            if (needDialog)
            {
                using var dialog = new SaveFileDialog
                {
                    Title = "Guardar proyecto",
                    Filter = "Base de datos SQLite (*.db)|*.db",
                    FileName = SafeFileName(ProjectTitle()) + ".db",
                    OverwritePrompt = true
                };

                if (dialog.ShowDialog(_shell) != DialogResult.OK) return;
                path = dialog.FileName;
            }

            var snapshot = CreateProjectSnapshot();
            var technicalIssues = new TechnicalRuleValidationService().Validate(snapshot).Take(12).ToList();
            if (technicalIssues.Count > 0)
            {
                string preview = string.Join(Environment.NewLine, technicalIssues.Select(x => $"• {x.Severity}: {x.Message}"));
                var response = MessageBox.Show(
                    $"La validación técnica detectó {technicalIssues.Count} observación(es):{Environment.NewLine}{Environment.NewLine}{preview}{Environment.NewLine}{Environment.NewLine}¿Quieres guardar de todos modos?",
                    "Validación técnica",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning);

                if (response != DialogResult.Yes)
                {
                    _shell.ShellLayout.Status.Text = "Guardado cancelado por validación técnica.";
                    return;
                }
            }

            BudgetValidationResult validation;
            using (_shell.ShellOps.BeginBusyOperation("Validando presupuesto antes de guardar..."))
            {
                validation = await _shell.ShellOps.RunBackgroundAsync(
                    "Validar proyecto antes de guardar",
                    () => _shell.ShellState.Services.Validation.ValidateProject(snapshot));
            }

            if (validation.HasErrors)
            {
                string preview = string.Join("\n", validation.Issues
                    .Where(x => x.Severity == BudgetValidationSeverity.Error)
                    .Take(8)
                    .Select(x => $"• {x.Code}: {x.Message}"));

                var response = MessageBox.Show(
                    $"El auditor de presupuesto detectó {validation.Summary}.\n\n{preview}\n\n¿Quieres guardar de todos modos?",
                    "Validación de presupuesto",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning);

                if (response != DialogResult.Yes)
                {
                    _shell.ShellLayout.Status.Text = $"Guardado cancelado · Validación: {validation.Summary}";
                    return;
                }
            }

            _shell.ShellState.CurrentProjectPath = path;
            _shell.ShellOps.AddRecentFile(path);
            _shell.ShellOps.SaveUserPreferences();
            _shell.ShellPersistence.MarkProjectSaved();
            _shell.ShellPersistence.DeleteAutoSaveFile(previousAutoSavePath);
            _shell.ShellPersistence.DeleteAutoSaveFile(_shell.ShellPersistence.GetCurrentAutoSavePath());
            _shell.ShellPersistence.QueueAllSQLiteScopes();
            await _shell.ShellPersistence.PersistProjectToSQLiteAsync("guardado manual", force: true, snapshotOverride: snapshot);
            RefreshChrome();
            _shell.ShellLayout.Status.Text = $"Proyecto guardado: {Path.GetFileName(path)}";
            ErrorReporter.Info("Guardar proyecto", $"Proyecto guardado correctamente: {Path.GetFileName(path)}");
            _shell.ShellPresentation.ShowToast("Proyecto guardado", Path.GetFileName(path), ToastKind.Success);
        }
        catch (Exception ex)
        {
            _shell.ShellPresentation.ReportHandledException(ex, "Guardar proyecto", showUser: true);
        }
    }

    internal async Task ExportToJsonAsync()
    {
        try
        {
            using var dialog = new SaveFileDialog
            {
                Title = "Exportar proyecto como JSON",
                Filter = "Proyecto Presupuesto PRO (*.pepro)|*.pepro|JSON (*.json)|*.json",
                FileName = SafeFileName(ProjectTitle()) + ".pepro",
                OverwritePrompt = true
            };
            if (dialog.ShowDialog(_shell) != DialogResult.OK) return;

            var snapshot = CreateProjectSnapshot();
            using (_shell.ShellOps.BeginBusyOperation("Exportando proyecto a JSON..."))
            {
                await _shell.ShellState.Services.ProjectRepository.SaveProjectFileAsync(dialog.FileName, snapshot, ProjectJsonOptions());
            }
            _shell.ShellLayout.Status.Text = $"Exportado: {Path.GetFileName(dialog.FileName)}";
            _shell.ShellPresentation.ShowToast("Proyecto exportado", Path.GetFileName(dialog.FileName), ToastKind.Success);
        }
        catch (Exception ex)
        {
            _shell.ShellPresentation.ReportHandledException(ex, "Exportar proyecto", showUser: true);
        }
    }

    internal async void LoadProjectWithDialog()
    {
        try
        {
            using var dialog = new OpenFileDialog
            {
                Title = "Cargar proyecto",
                Filter = "Base de datos SQLite (*.db;*.pepro.db)|*.db;*.pepro.db|Proyecto JSON (*.pepro;*.json)|*.pepro;*.json|Todos los archivos (*.*)|*.*",
                Multiselect = false
            };

            if (dialog.ShowDialog(_shell) != DialogResult.OK) return;

            if (dialog.FileName.EndsWith(".db", StringComparison.OrdinalIgnoreCase))
            {
                await _shell.ShellPersistence.LoadProjectFromSQLiteAsync(dialog.FileName, keepProjectPath: "");
                _shell.ShellPersistence.MarkProjectDirty();
                NavigateAfterProjectLoad();
                _shell.ShellLayout.Status.Text = $"Proyecto SQLite cargado: {Path.GetFileName(dialog.FileName)}";
                return;
            }

            ProjectFileData data;
            using (_shell.ShellOps.BeginBusyOperation("Cargando proyecto sin bloquear la interfaz..."))
            {
                data = await _shell.ShellState.Services.ProjectRepository.LoadProjectFileAsync(dialog.FileName, ProjectJsonOptions());
            }

            ApplyProjectSnapshot(data);
            _shell.ShellState.CurrentProjectPath = dialog.FileName;
            _shell.ShellOps.AddRecentFile(dialog.FileName);
            _shell.ShellOps.SaveUserPreferences();
            _shell.ShellPersistence.MarkProjectSaved();
            bool restoredAutoSave = _shell.ShellPersistence.OfferRestoreAutosaveForProject(dialog.FileName);
            bool restoredSQLite = !restoredAutoSave && await _shell.ShellPersistence.OfferRestoreSQLiteForProjectAsync(dialog.FileName);
            NavigateAfterProjectLoad();
            _shell.ShellPersistence.QueueAllSQLiteScopes();
            await _shell.ShellPersistence.PersistProjectToSQLiteAsync("proyecto cargado", force: true);
            _shell.ShellLayout.Status.Text = restoredAutoSave
                ? $"Proyecto cargado con autoguardado recuperado: {Path.GetFileName(dialog.FileName)}"
                : restoredSQLite
                    ? $"Proyecto cargado con SQLite recuperado: {Path.GetFileName(dialog.FileName)}"
                    : $"Proyecto cargado: {Path.GetFileName(dialog.FileName)}";
            ErrorReporter.Info("Cargar proyecto", $"Proyecto cargado: {Path.GetFileName(dialog.FileName)}");
        }
        catch (Exception ex)
        {
            _shell.ShellPresentation.ReportHandledException(ex, "Cargar proyecto", showUser: true);
        }
    }

    internal string SafeFileName(string text)
        => AppTextValidator.MakeSafeFileName(text, "Proyecto", 80);

    internal void EditProjectSettings()
    {
        using var form = new Form
        {
            Text = "Datos del proyecto",
            StartPosition = FormStartPosition.CenterParent,
            Size = AppTheme.Scale(new Size(900, 860)),
            MinimumSize = AppTheme.Scale(new Size(860, 720)),
            AutoScaleMode = AutoScaleMode.Dpi,
            AutoScroll = true,
            MinimizeBox = false,
            MaximizeBox = false,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            BackColor = AppTheme.Panel
        };

        TextBox Txt(string value, int maxLength) => new MaterialTextBox
        {
            Dock = DockStyle.Fill,
            Text = value,
            BorderStyle = BorderStyle.None,
            MaxLength = maxLength
        };

        string ApuModeLabel(BudgetApuMode mode) => mode switch
        {
            BudgetApuMode.CubicacionManda => "Modo 1 · Cubicación manda",
            BudgetApuMode.ApuManda => "Modo 2 · APU manda",
            BudgetApuMode.CubicacionMasApuComplementarios => "Modo 3 · Cubicación + APU complementario",
            BudgetApuMode.Manual => "Modo 4 · Manual",
            _ => "Modo 3 · Cubicación + APU complementario"
        };

        BudgetApuMode ParseApuModeLabel(string? value)
        {
            value ??= string.Empty;
            if (value.Contains("Modo 1")) return BudgetApuMode.CubicacionManda;
            if (value.Contains("Modo 2")) return BudgetApuMode.ApuManda;
            if (value.Contains("Modo 4")) return BudgetApuMode.Manual;
            return BudgetApuMode.CubicacionMasApuComplementarios;
        }

        var txtNombre = Txt(ProjectTitle(), 80);
        var txtCliente = new ComboBox
        {
            Dock = DockStyle.Fill,
            DropDownStyle = ComboBoxStyle.DropDown,
            AutoCompleteMode = AutoCompleteMode.SuggestAppend,
            AutoCompleteSource = AutoCompleteSource.CustomSource,
            Font = AppTheme.Fonts.Body(),
            Text = _shell.ShellState.CurrentClientName,
            MaxLength = 80
        };
        var txtUbicacion = Txt(_shell.ShellState.CurrentLocation, 120);
        var txtUsuario = Txt(UserDisplayName(), 60);
        var txtRol = Txt(UserRole(), 50);
        var txtUf = Txt(_shell.ShellState.ValorUfClp > 0 ? _shell.ShellState.ValorUfClp.ToString("N0") : "", 20);
        var cboMoneda = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
        cboMoneda.Items.AddRange(new object[] { "UF", "CLP", "USD" });
        cboMoneda.SelectedItem = _shell.ShellOps.NormalizeProjectCurrency(_shell.ShellState.ProjectCurrency);
        if (cboMoneda.SelectedIndex < 0) cboMoneda.SelectedIndex = 0;
        var txtUsd = Txt(_shell.ShellState.TipoCambioUsdClp > 0 ? _shell.ShellState.TipoCambioUsdClp.ToString("N2") : "", 20);
        var chkAuto = new CheckBox { Dock = DockStyle.Fill, Text = "Actualizar UF y dólar automáticamente al abrir/consultar", Checked = _shell.ShellState.AutoActualizarIndicadores, ForeColor = AppTheme.TextDark, Font = AppTheme.Fonts.Body() };
        var txtM2 = Txt(_shell.ShellState.MetrosCuadrados > 0 ? _shell.ShellState.MetrosCuadrados.ToString("N2") : "", 20);
        var txtGg = Txt(_shell.ShellState.GastosGeneralesPct.ToString("N2"), 12);
        var txtUtil = Txt(_shell.ShellState.UtilidadPct.ToString("N2"), 12);
        var txtHerr = Txt(_shell.ShellState.HerramientasPct.ToString("N2"), 12);
        var txtMerma = Txt(_shell.ShellState.MermasPct.ToString("N2"), 12);
        var txtRiesgo = Txt(_shell.ShellState.RiesgoPct.ToString("N2"), 12);
        var txtDesc = Txt(_shell.ShellState.DescuentoPct.ToString("N2"), 12);
        var txtIva = Txt(_shell.ShellState.IvaPct.ToString("N2"), 12);
        var chkIva = new CheckBox { Dock = DockStyle.Fill, Text = "Incluir IVA dentro del total venta", Checked = _shell.ShellState.IncluirIvaEnTotal, ForeColor = AppTheme.TextDark, Font = AppTheme.Fonts.Body() };
        var cboApuMode = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, Font = AppTheme.Fonts.Body() };
        cboApuMode.Items.AddRange(new object[]
        {
            ApuModeLabel(BudgetApuMode.CubicacionManda),
            ApuModeLabel(BudgetApuMode.ApuManda),
            ApuModeLabel(BudgetApuMode.CubicacionMasApuComplementarios),
            ApuModeLabel(BudgetApuMode.Manual)
        });
        cboApuMode.SelectedItem = ApuModeLabel(_shell.ShellState.ApuCostingMode);
        if (cboApuMode.SelectedIndex < 0) cboApuMode.SelectedIndex = 2;

        var builder = new FormRowBuilder(AppTheme.FormLabelColumnWidth, boldLabels: true)
            .Row("Nombre proyecto", txtNombre)
            .Row("Cliente", txtCliente)
            .Row("Ubicación", txtUbicacion)
            .Row("Usuario", txtUsuario)
            .Row("Cargo / rol", txtRol)
            .Row("Valor UF en CLP", txtUf)
            .Row("Moneda presupuesto", cboMoneda)
            .Row("Dólar observado CLP", txtUsd)
            .Row("Indicadores", chkAuto)
            .Row("m² construidos", txtM2)
            .Row("Gastos generales %", txtGg)
            .Row("Utilidad / margen %", txtUtil)
            .Row("Herramientas %", txtHerr)
            .Row("Mermas %", txtMerma)
            .Row("Riesgo / imprevistos %", txtRiesgo)
            .Row("Descuento %", txtDesc)
            .Row("IVA %", txtIva)
            .Row("Total con IVA", chkIva)
            .Row("Política Cubicación/APU", cboApuMode);

        var help = new Label
        {
            Text = "Validación activa: nombre del proyecto máximo 80 caracteres y compatible con nombres de archivo. Cliente, usuario y cargo tienen largo máximo. No se permiten saltos de línea ni caracteres invisibles.",
            ForeColor = AppTheme.Muted,
            Font = AppTheme.Fonts.BodySmall(),
            Padding = AppTheme.Pad(0, 4, 0, 0),
            AutoSize = true
        };
        builder.Multiline("Ayuda", help, height: 48);

        var errorProvider = new ErrorProvider
        {
            BlinkStyle = ErrorBlinkStyle.NeverBlink,
            ContainerControl = form
        };

        string cleanedNombre = ProjectTitle();
        string cleanedCliente = _shell.ShellState.CurrentClientName;
        string cleanedUbicacion = _shell.ShellState.CurrentLocation;
        string cleanedUsuario = UserDisplayName();
        string cleanedRol = UserRole();

        bool ValidateDialog(bool showMessage)
        {
            var validations = new List<(Control Box, TextValidationResult Result)>
            {
                (txtNombre, AppTextValidator.ValidateText(txtNombre.Text, "Nombre proyecto", "Proyecto sin nombre", 80, required: true, mustBeFileNameSafe: true)),
                (txtCliente, AppTextValidator.ValidateText(txtCliente.Text, "Cliente", "Cliente sin nombre", 80, required: true, mustBeFileNameSafe: false)),
                (txtUbicacion, AppTextValidator.ValidateText(txtUbicacion.Text, "Ubicación", "Sin ubicación", 120, required: false, mustBeFileNameSafe: false)),
                (txtUsuario, AppTextValidator.ValidateText(txtUsuario.Text, "Usuario", Environment.UserName, 60, required: true, mustBeFileNameSafe: false)),
                (txtRol, AppTextValidator.ValidateText(txtRol.Text, "Cargo / rol", "Usuario", 50, required: false, mustBeFileNameSafe: false))
            };

            foreach (var validation in validations)
            {
                string error = validation.Result.IsValid ? "" : string.Join(Environment.NewLine, validation.Result.Errors);
                errorProvider.SetError(validation.Box, error);
            }

            var errors = validations
                .SelectMany(v => v.Result.Errors)
                .ToList();

            decimal uf = _shell.ShellOps.ParseDecimal(txtUf.Text);
            decimal usd = _shell.ShellOps.ParseDecimal(txtUsd.Text);
            decimal m2 = _shell.ShellOps.ParseDecimal(txtM2.Text);
            decimal gg = _shell.ShellOps.ParseDecimal(txtGg.Text);
            decimal util = _shell.ShellOps.ParseDecimal(txtUtil.Text);
            decimal herr = _shell.ShellOps.ParseDecimal(txtHerr.Text);
            decimal merma = _shell.ShellOps.ParseDecimal(txtMerma.Text);
            decimal riesgo = _shell.ShellOps.ParseDecimal(txtRiesgo.Text);
            decimal desc = _shell.ShellOps.ParseDecimal(txtDesc.Text);
            decimal iva = _shell.ShellOps.ParseDecimal(txtIva.Text);

            if (uf < 0) errors.Add("Valor UF en CLP: no puede ser negativo.");
            if (usd < 0) errors.Add("Dólar observado CLP: no puede ser negativo.");
            if (_shell.ShellOps.NormalizeProjectCurrency(Convert.ToString(cboMoneda.SelectedItem)) == "CLP" && uf <= 0) errors.Add("Para presupuestar en CLP debes indicar el valor UF en CLP.");
            if (_shell.ShellOps.NormalizeProjectCurrency(Convert.ToString(cboMoneda.SelectedItem)) == "USD" && (uf <= 0 || usd <= 0)) errors.Add("Para presupuestar en USD debes indicar UF en CLP y dólar observado CLP.");
            if (m2 < 0) errors.Add("m² construidos: no puede ser negativo.");
            if (gg < 0 || gg > 100) errors.Add("Gastos generales %: debe estar entre 0 y 100.");
            if (util < 0 || util > 100) errors.Add("Utilidad / margen %: debe estar entre 0 y 100.");
            if (herr < 0 || herr > 100) errors.Add("Herramientas %: debe estar entre 0 y 100.");
            if (merma < 0 || merma > 100) errors.Add("Mermas %: debe estar entre 0 y 100.");
            if (riesgo < 0 || riesgo > 100) errors.Add("Riesgo / imprevistos %: debe estar entre 0 y 100.");
            if (desc < 0 || desc > 100) errors.Add("Descuento %: debe estar entre 0 y 100.");
            if (iva < 0 || iva > 100) errors.Add("IVA %: debe estar entre 0 y 100.");

            if (errors.Count > 0)
            {
                if (showMessage)
                {
                    MessageBox.Show(
                         "Corrige estos datos antes de guardar:\n\n" + string.Join("\n", errors),
                         "Validación de datos",
                         MessageBoxButtons.OK,
                         MessageBoxIcon.Warning);

                    var firstInvalid = validations.FirstOrDefault(v => !v.Result.IsValid).Box;
                    if (firstInvalid != null)
                    {
                        firstInvalid.Focus();
                        if (firstInvalid is TextBox firstTextBox) firstTextBox.SelectAll();
                        else if (firstInvalid is ComboBox firstComboBox) firstComboBox.SelectAll();
                    }
                }
                return false;
            }

            cleanedNombre = validations[0].Result.CleanedText;
            cleanedCliente = validations[1].Result.CleanedText;
            cleanedUbicacion = validations[2].Result.CleanedText;
            cleanedUsuario = validations[3].Result.CleanedText;
            cleanedRol = validations[4].Result.CleanedText;
            return true;
        }

        var controlsForEvents = new Control[] { txtNombre, txtCliente, txtUbicacion, txtUsuario, txtRol, txtUf, cboMoneda, txtUsd, chkAuto, txtM2, txtGg, txtUtil, txtHerr, txtMerma, txtRiesgo, txtDesc, txtIva, chkIva, cboApuMode };
        foreach (var ctrl in controlsForEvents)
        {
            if (ctrl is TextBox tb) tb.TextChanged += (_, _) => ValidateDialog(showMessage: false);
            else if (ctrl is ComboBox cb)
            {
                cb.SelectedIndexChanged += (_, _) => ValidateDialog(showMessage: false);
                cb.TextChanged += (_, _) => ValidateDialog(showMessage: false);
            }
            else if (ctrl is CheckBox ch) ch.CheckedChanged += (_, _) => ValidateDialog(showMessage: false);
        }

        var buttons = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.RightToLeft,
            BackColor = AppTheme.Panel,
            WrapContents = false,
            Margin = Padding.Empty
        };
        var ok = _shell.ShellPresentation.ActionButton("Guardar", AppTheme.Navy, Color.White, 110);
        var cancel = _shell.ShellPresentation.ActionButton("Cancelar", Color.White, AppTheme.Navy, 110);
        cancel.DialogResult = DialogResult.Cancel;
        ok.Click += (_, _) =>
        {
            if (!ValidateDialog(showMessage: true)) return;
            form.DialogResult = DialogResult.OK;
            form.Close();
        };
        buttons.Controls.Add(ok);
        buttons.Controls.Add(cancel);

        builder.FullWidth(buttons, height: 44);

        var table = builder.Build();
        table.BackColor = AppTheme.Panel;
        form.Controls.Add(table);

        form.AcceptButton = ok;
        form.CancelButton = cancel;

        ValidateDialog(showMessage: false);
        _shell.ShellPresentation.ApplyReadableTextLayoutTo(form);

        if (form.ShowDialog(_shell) != DialogResult.OK) return;

        _shell.ShellOps.PushUndoPoint("Editar datos del proyecto");

        _shell.ShellState.CurrentProjectName = cleanedNombre;
        _shell.ShellState.CurrentClientName = cleanedCliente;
        _shell.ShellState.CurrentLocation = cleanedUbicacion;
        _shell.ShellState.CurrentUserName = cleanedUsuario;
        _shell.ShellState.CurrentUserRole = cleanedRol;
        _shell.ShellState.ValorUfClp = _shell.ShellOps.ParseDecimal(txtUf.Text);
        _shell.ShellState.ProjectCurrency = _shell.ShellOps.NormalizeProjectCurrency(Convert.ToString(cboMoneda.SelectedItem));
        _shell.ShellState.TipoCambioUsdClp = _shell.ShellOps.ParseDecimal(txtUsd.Text);
        _shell.ShellState.AutoActualizarIndicadores = chkAuto.Checked;
        _shell.ShellState.MetrosCuadrados = _shell.ShellOps.ParseDecimal(txtM2.Text);
        _shell.ShellState.GastosGeneralesPct = _shell.ShellOps.ParseDecimal(txtGg.Text);
        _shell.ShellState.UtilidadPct = _shell.ShellOps.ParseDecimal(txtUtil.Text);
        _shell.ShellState.HerramientasPct = _shell.ShellOps.ParseDecimal(txtHerr.Text);
        _shell.ShellState.MermasPct = _shell.ShellOps.ParseDecimal(txtMerma.Text);
        _shell.ShellState.RiesgoPct = _shell.ShellOps.ParseDecimal(txtRiesgo.Text);
        _shell.ShellState.DescuentoPct = _shell.ShellOps.ParseDecimal(txtDesc.Text);
        _shell.ShellState.IvaPct = _shell.ShellOps.ParseDecimal(txtIva.Text);
        _shell.ShellState.IncluirIvaEnTotal = chkIva.Checked;
        _shell.ShellState.ApuCostingMode = ParseApuModeLabel(Convert.ToString(cboApuMode.SelectedItem));
        if (_shell.ShellState.GastosGeneralesPct < 0) _shell.ShellState.GastosGeneralesPct = 0;
        if (_shell.ShellState.UtilidadPct < 0) _shell.ShellState.UtilidadPct = 0;
        if (_shell.ShellState.HerramientasPct < 0) _shell.ShellState.HerramientasPct = 0;
        if (_shell.ShellState.MermasPct < 0) _shell.ShellState.MermasPct = 0;
        if (_shell.ShellState.RiesgoPct < 0) _shell.ShellState.RiesgoPct = 0;
        if (_shell.ShellState.DescuentoPct < 0) _shell.ShellState.DescuentoPct = 0;
        if (_shell.ShellState.IvaPct < 0) _shell.ShellState.IvaPct = 0;
        _shell.ShellState.ProjectModifiedAt = DateTime.Now;
        _shell.ShellPersistence.MarkProjectDirty();

        RefreshChrome();

        _shell.ShellNavigation.ClearWorkspaceControls();
        if (_shell.ShellState.CurrentPage == "Proyecto") _shell.ShellNavigation.RenderPage(NavigationPage.Proyecto);
        else if (_shell.ShellState.CurrentPage == "Dashboard") _shell.ShellNavigation.RenderPage(NavigationPage.Dashboard);
        else if (_shell.ShellState.CurrentPage == "HojaCosto") _shell.ShellNavigation.RenderPage(NavigationPage.HojaCosto);
        else if (_shell.ShellState.CurrentPage == "Exportar") _shell.ShellNavigation.RenderPage(NavigationPage.Exportar);
        _shell.ShellLayout.Status.Text = "Datos del proyecto actualizados.";
    }

    internal void UpdateAutoSaveStatusBar()
    {
        try
        {
            var modernStatusBar = _shell.ShellLayout.ModernStatusBar;
            if (modernStatusBar == null) return;

            if (_shell.ShellPersistence.HasUnsavedChanges)
            {
                modernStatusBar.UpdateAutoSaveStatus(
                    "Sin guardar",
                    Color.FromArgb(255, 248, 225),
                    AppTheme.Orange,
                    Color.FromArgb(115, 82, 0),
                    animatePulse: true);
                return;
            }

            DateTime bestSaved = _shell.ShellPersistence.LastSQLiteSaveAt > _shell.ShellPersistence.LastAutoSaveAt
                ? _shell.ShellPersistence.LastSQLiteSaveAt
                : _shell.ShellPersistence.LastAutoSaveAt;

            if (bestSaved == DateTime.MinValue)
            {
                modernStatusBar.UpdateAutoSaveStatus(
                    "Preparado",
                    Color.FromArgb(241, 245, 249),
                    Color.FromArgb(160, 174, 192),
                    Color.FromArgb(71, 85, 105));
            }
            else
            {
                modernStatusBar.UpdateAutoSaveStatus(
                    $"Guardado hace {FormatSavedAgo(bestSaved)}",
                    Color.FromArgb(230, 247, 237),
                    AppTheme.Green,
                    Color.FromArgb(19, 115, 51));
            }
        }
        catch
        {
        }
    }

    private static string FormatSavedAgo(DateTime savedAt)
    {
        var elapsed = DateTime.Now - savedAt;
        if (elapsed.TotalSeconds < 10) return "ahora";
        if (elapsed.TotalSeconds < 60) return $"{(int)elapsed.TotalSeconds}s";
        if (elapsed.TotalMinutes < 60) return $"{(int)elapsed.TotalMinutes} min";
        return savedAt.ToString("HH:mm");
    }

    internal string NormalizeBudgetStatus(string status)
        => BudgetWorkflowStatusService.Normalize(status);

    internal string RemoveAccents(string text)
    {
        string normalized = text.Normalize(NormalizationForm.FormD);
        var chars = normalized
            .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            .ToArray();
        return new string(chars).Normalize(NormalizationForm.FormC);
    }

    internal void SetBudgetWorkflowStatus(string status, bool markDirty)
        => SetBudgetWorkflowStatus(status, markDirty, addHistory: false, note: "");

    internal void SetBudgetWorkflowStatus(string status, bool markDirty, bool addHistory, string note)
    {
        var transition = BudgetWorkflowStatusService.TryApplyTransition(
            _shell.ShellState.ProjectInfo,
            status,
            UserDisplayName(),
            note,
            addHistory,
            enforceTransitions: addHistory);

        if (!transition.Ok)
        {
            if (!_shell.ShellLayout.Status.IsDisposed) _shell.ShellLayout.Status.Text = transition.Message;
            MessageBox.Show(transition.Message, "Estado del presupuesto", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        _shell.ShellState.CurrentBudgetStatus = transition.NextStatus;

        if (markDirty)
            _shell.ShellPersistence.MarkProjectDirty("project_info");

        UpdateBudgetStatusBar();
        if (!_shell.ShellLayout.Status.IsDisposed) _shell.ShellLayout.Status.Text = $"{transition.Message} · {ProjectTitle()}";
    }

    internal void UpdateBudgetStatusBar()
    {
        try
        {
            var modernStatusBar = _shell.ShellLayout.ModernStatusBar;
            if (modernStatusBar != null)
            {
                modernStatusBar.UpdateBudgetStatus(_shell.ShellState.CurrentBudgetStatus);
                string savedState = _shell.ShellPersistence.HasUnsavedChanges ? "sin guardar" : "guardado";
                var totals = _shell.ShellOps.GetProjectTotals();
                modernStatusBar.UpdateBudgetLabel($"Total {totals.Total:N3} UF · {savedState}");
            }

            UpdateAutoSaveStatusBar();
        }
        catch
        {
        }
    }

    internal void HandleNavBarKpiEdit(object? sender, AppNavKpiEditArgs args)
    {
        switch (args.Field)
        {
            case "Estado":
                ShowBudgetStatusMenu(args.Anchor);
                break;
            case "ValorUf":
                InlineEditDecimal(args.Anchor, args.Title, _shell.ShellState.ValorUfClp, v => _shell.ShellState.ValorUfClp = v);
                break;
            case "GG":
                InlineEditDecimal(args.Anchor, args.Title, _shell.ShellState.GastosGeneralesPct, v => _shell.ShellState.GastosGeneralesPct = v);
                break;
            case "Utilidad":
                InlineEditDecimal(args.Anchor, args.Title, _shell.ShellState.UtilidadPct, v => _shell.ShellState.UtilidadPct = v);
                break;
        }
    }

    internal void UpdateNavBarData()
    {
        var appNavigationBar = _shell.ShellLayout.AppNavigationBar;
        if (appNavigationBar == null) return;
        try
        {
            var cost = _shell.ShellOps.GetCachedBudgetCostBreakdown();
            appNavigationBar.UpdateKpis(cost.TotalVentaUf, cost.CostoDirectoUf, cost.MargenRealPct);
        }
        catch { appNavigationBar.UpdateKpis(0, 0, 0); }
        appNavigationBar.UpdateProjectParams(
            _shell.ShellState.CurrentBudgetStatus,
            _shell.ShellState.ValorUfClp,
            _shell.ShellState.GastosGeneralesPct,
            _shell.ShellState.UtilidadPct,
            ActiveVersionLabel());
    }

    private string ActiveVersionLabel()
    {
        try
        {
            var v = _shell.ShellState.BudgetVersions.FirstOrDefault(x =>
                string.Equals(x.Id, _shell.ShellState.ActiveBudgetVersionId, StringComparison.OrdinalIgnoreCase));
            if (v != null) return string.IsNullOrWhiteSpace(v.Codigo) ? v.Nombre : v.Codigo;
            return _shell.ShellState.BudgetVersions.Count > 0 ? "Base" : "Única";
        }
        catch { return "Única"; }
    }

    internal void ShowBudgetStatusMenu(Control anchor)
    {
        var menu = new ContextMenuStrip { ShowImageMargin = false };

        foreach (string label in BudgetWorkflowStatusService.Statuses.ToArray())
        {
            var item = new ToolStripMenuItem(label);
            item.Font = AppTheme.Fonts.Body(string.Equals(NormalizeBudgetStatus(label), _shell.ShellState.CurrentBudgetStatus, StringComparison.OrdinalIgnoreCase) ? FontStyle.Bold : FontStyle.Regular);
            item.Click += (_, _) => _shell.ShellOps.ChangeBudgetStatusWithDialog(label);
            menu.Items.Add(item);
        }

        menu.Items.Add(new ToolStripSeparator());
        var history = new ToolStripMenuItem("Ver historial de estados...");
        history.Click += (_, _) => _shell.ShellOps.ShowBudgetStatusHistoryDialog();
        menu.Items.Add(history);

        menu.Show(anchor, new Point(0, anchor.Height));
    }

    private void InlineEditDecimal(Control anchor, string title, decimal current, Action<decimal> apply)
    {
        using var pop = new Form
        {
            Text = title,
            FormBorderStyle = FormBorderStyle.FixedToolWindow,
            StartPosition = FormStartPosition.Manual,
            MinimizeBox = false,
            MaximizeBox = false,
            ShowInTaskbar = false,
            ClientSize = new Size(224, 86),
            BackColor = Color.White,
            Font = AppTheme.Fonts.Body()
        };
        var lbl = new Label { Left = 12, Top = 8, Width = 200, Height = 16, Text = title, Font = AppTheme.Fonts.Caption(FontStyle.Bold), ForeColor = AppTheme.Muted };
        var tb = new TextBox { Left = 12, Top = 28, Width = 142, Font = AppTheme.Fonts.Body(), Text = current.ToString("0.######", CultureInfo.CurrentCulture) };
        var ok = _shell.ShellPresentation.ActionButton("OK", AppTheme.Navy, Color.White, 56);
        ok.SetBounds(158, 27, 54, 26);
        ok.DialogResult = DialogResult.OK;
        pop.Controls.AddRange(new Control[] { lbl, tb, ok });
        pop.AcceptButton = ok;
        try { pop.Location = anchor.PointToScreen(new Point(0, anchor.Height + 2)); } catch { }
        tb.SelectAll();
        if (pop.ShowDialog(_shell) != DialogResult.OK) return;

        decimal v = _shell.ShellOps.ParseDecimal(tb.Text);
        if (v < 0) v = 0;
        apply(v);
        _shell.ShellState.ProjectModifiedAt = DateTime.Now;
        _shell.ShellPersistence.MarkProjectDirty();
        _shell.ShellOps.InvalidateBudgetCalculationCache("parámetros barra superior");
        RefreshChrome();
        _shell.ShellPresentation.UpdateModernStatusBar("Parámetro actualizado", title);
    }

    internal void RecalculateBudgetNow()
    {
        _shell.ShellOps.InvalidateBudgetCalculationCache("recálculo manual");
        try { _ = _shell.ShellOps.GetCachedBudgetCostBreakdown(); } catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[PE] Shell: recálculo manual de presupuesto: {ex.Message}"); }
        RefreshChrome();
        _shell.ShellPresentation.UpdateModernStatusBar("Recalculado", "Presupuesto actualizado");
    }
}
