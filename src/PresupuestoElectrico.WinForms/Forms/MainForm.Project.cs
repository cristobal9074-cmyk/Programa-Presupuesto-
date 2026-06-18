using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Xml.Linq;
using System.Text.RegularExpressions;
using System.Text;
using System.Text.Json;
using System.IO.Compression;
using System.Windows.Forms;
using System.Threading.Tasks;

namespace PresupuestoElectrico;

public sealed partial class MainForm
{
    private string UserDisplayName()
    {
        return string.IsNullOrWhiteSpace(currentUserName) ? Environment.UserName : currentUserName.Trim();
    }


    private string UserRole()
    {
        return string.IsNullOrWhiteSpace(currentUserRole) ? "Usuario" : currentUserRole.Trim();
    }


    private string UserInitials()
    {
        string name = UserDisplayName();
        var parts = Regex.Split(name, @"\s+").Where(p => !string.IsNullOrWhiteSpace(p)).ToList();
        if (parts.Count >= 2)
            return (parts[0][0].ToString() + parts[1][0].ToString()).ToUpperInvariant();

        string compact = Regex.Replace(name, @"[^A-Za-z0-9ÁÉÍÓÚÑáéíóúñ]", "");
        if (compact.Length >= 2) return compact.Substring(0, 2).ToUpperInvariant();
        if (compact.Length == 1) return compact.ToUpperInvariant();
        return "US";
    }


    private string UserHeaderText()
    {
        return $"{UserInitials()}   {UserDisplayName()}\n     {UserRole()}  ˅";
    }


    private string ProjectTitle()
    {
        return string.IsNullOrWhiteSpace(currentProjectName) ? "Proyecto sin nombre" : currentProjectName.Trim();
    }


    private void RefreshChrome()
    {
        try
        {
            UpdateCustomTitleBarState();
            BuildPageHeader();
            BuildSidebar();
            status.Text = $"Listo · Proyecto {ProjectTitle()} · Moneda {ProjectCurrencyLabel()}";
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Actualizar encabezado y navegación", showUser: false);
        }
    }

    // Al abrir un proyecto con itemizado, ir directo a la mesa de trabajo (Cubicación).
    // Si no hay itemizado todavía, el resumen es más útil como punto de partida.
    private void NavigateAfterProjectLoad()
    {
        string target = Itemizado.Count > 0 ? "Cubicacion" : "Dashboard";
        navigationPresenter.NavigateTo(target);
        ClearWorkspaceControls();
        UpdateCustomTitleBarState();
        BuildPageHeader();
        BuildSidebar();
        if (target == "Cubicacion")
            pageRenderers.RenderOrDefault(NavigationPage.Cubicacion);
        else
            pageRenderers.RenderOrDefault(NavigationPage.Dashboard);
    }


    private ProjectFileData CreateProjectSnapshot()
    {
        projectModifiedAt = DateTime.Now;
        EnsureBudgetStatusHistoryInitialized();
        projectSession.Data.Calculadora = GetCalculadoraSnapshot();
        return projectSession.CreateSnapshot();
    }


    private void ApplyProjectSnapshot(ProjectFileData data)
    {
        projectSession.ApplySnapshot(data, markDirty: false);

        LoadCalculadoraSnapshot(data.Calculadora);
        if (!string.IsNullOrWhiteSpace(projectSession.ActiveVersionId) && !BudgetVersions.Any(v => v.Id == projectSession.ActiveVersionId))
            projectSession.ActiveVersionId = BudgetVersions.FirstOrDefault()?.Id ?? "";

        currentItemId = Itemizado.FirstOrDefault(x => !x.EsTitulo)?.Id ?? "";
        ResetCubicacionPaging();
        InvalidateMaterialSearchIndex();
        InvalidateBudgetCalculationCache("cargar proyecto");
    }


    private JsonSerializerOptions ProjectJsonOptions()
    {
        return new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNameCaseInsensitive = true
        };
    }


    private async void SaveProjectWithDialog(bool saveAs)
    {
        try
        {
            SaveCurrentUiStateSafe();

            string previousAutoSavePath = GetCurrentAutoSavePath();
            string path = currentProjectPath;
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

                if (dialog.ShowDialog(this) != DialogResult.OK) return;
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
                    status.Text = "Guardado cancelado por validación técnica.";
                    return;
                }
            }

            BudgetValidationResult validation;
            using (BeginBusyOperation("Validando presupuesto antes de guardar..."))
            {
                validation = await RunBackgroundAsync("Validar proyecto antes de guardar", () => services.Validation.ValidateProject(snapshot));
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
                    status.Text = $"Guardado cancelado · Validación: {validation.Summary}";
                    return;
                }
            }

            currentProjectPath = path;
            AddRecentFile(path);
            UserPreferencesStore.Save(_prefs);
            MarkProjectSaved();
            DeleteAutoSaveFile(previousAutoSavePath);
            DeleteAutoSaveFile(GetCurrentAutoSavePath());
            QueueAllSQLiteScopes();
            await PersistProjectToSQLiteAsync("guardado manual", force: true, snapshotOverride: snapshot);
            SyncCurrentProjectToCrm();
            RefreshChrome();
            status.Text = $"Proyecto guardado: {Path.GetFileName(path)}";
            ErrorReporter.Info("Guardar proyecto", $"Proyecto guardado correctamente: {Path.GetFileName(path)}");
            ShowToast("Proyecto guardado", Path.GetFileName(path), ToastKind.Success);
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Guardar proyecto", showUser: true);
        }
    }

    private async Task ExportToJsonAsync()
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
            if (dialog.ShowDialog(this) != DialogResult.OK) return;

            var snapshot = CreateProjectSnapshot();
            using (BeginBusyOperation("Exportando proyecto a JSON..."))
            {
                await services.ProjectRepository.SaveProjectFileAsync(dialog.FileName, snapshot, ProjectJsonOptions());
            }
            status.Text = $"Exportado: {Path.GetFileName(dialog.FileName)}";
            ShowToast("Proyecto exportado", Path.GetFileName(dialog.FileName), ToastKind.Success);
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Exportar proyecto", showUser: true);
        }
    }


    private async void LoadProjectWithDialog()
    {
        try
        {
            using var dialog = new OpenFileDialog
            {
                Title = "Cargar proyecto",
                Filter = "Base de datos SQLite (*.db;*.pepro.db)|*.db;*.pepro.db|Proyecto JSON (*.pepro;*.json)|*.pepro;*.json|Todos los archivos (*.*)|*.*",
                Multiselect = false
            };

            if (dialog.ShowDialog(this) != DialogResult.OK) return;

            if (dialog.FileName.EndsWith(".db", StringComparison.OrdinalIgnoreCase))
            {
                await LoadProjectFromSQLiteAsync(dialog.FileName, keepProjectPath: "");
                MarkProjectDirty();
                NavigateAfterProjectLoad();
                status.Text = $"Proyecto SQLite cargado: {Path.GetFileName(dialog.FileName)}";
                return;
            }

            ProjectFileData data;
            using (BeginBusyOperation("Cargando proyecto sin bloquear la interfaz..."))
            {
                data = await services.ProjectRepository.LoadProjectFileAsync(dialog.FileName, ProjectJsonOptions());
            }

            ApplyProjectSnapshot(data);
            currentProjectPath = dialog.FileName;
            AddRecentFile(dialog.FileName);
            UserPreferencesStore.Save(_prefs);
            MarkProjectSaved();
            bool restoredAutoSave = OfferRestoreAutosaveForProject(dialog.FileName);
            bool restoredSQLite = !restoredAutoSave && await OfferRestoreSQLiteForProjectAsync(dialog.FileName);
            NavigateAfterProjectLoad();
            QueueAllSQLiteScopes();
            await PersistProjectToSQLiteAsync("proyecto cargado", force: true);
            status.Text = restoredAutoSave
                ? $"Proyecto cargado con autoguardado recuperado: {Path.GetFileName(dialog.FileName)}"
                : restoredSQLite
                    ? $"Proyecto cargado con SQLite recuperado: {Path.GetFileName(dialog.FileName)}"
                    : $"Proyecto cargado: {Path.GetFileName(dialog.FileName)}";
            ErrorReporter.Info("Cargar proyecto", $"Proyecto cargado: {Path.GetFileName(dialog.FileName)}");
        }
        catch (Exception ex)
        {
            ReportHandledException(ex, "Cargar proyecto", showUser: true);
        }
    }


    private string SafeFileName(string text)
    {
        return AppTextValidator.MakeSafeFileName(text, "Proyecto", 80);
    }


    private void EditProjectSettings()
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
            Text = currentClientName,
            MaxLength = 80
        };
        txtCliente.AutoCompleteCustomSource = BuildClientAutoCompleteSource();
        foreach (string clientName in GetCrmClientNames())
            txtCliente.Items.Add(clientName);
        var txtUbicacion = Txt(currentLocation, 120);
        var txtUsuario = Txt(UserDisplayName(), 60);
        var txtRol = Txt(UserRole(), 50);
        var txtUf = Txt(valorUfClp > 0 ? valorUfClp.ToString("N0") : "", 20);
        var cboMoneda = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
        cboMoneda.Items.AddRange(new object[] { "UF", "CLP", "USD" });
        cboMoneda.SelectedItem = NormalizeProjectCurrency(projectCurrency);
        if (cboMoneda.SelectedIndex < 0) cboMoneda.SelectedIndex = 0;
        var txtUsd = Txt(tipoCambioUsdClp > 0 ? tipoCambioUsdClp.ToString("N2") : "", 20);
        var chkAuto = new CheckBox { Dock = DockStyle.Fill, Text = "Actualizar UF y dólar automáticamente al abrir/consultar", Checked = autoActualizarIndicadores, ForeColor = AppTheme.TextDark, Font = AppTheme.Fonts.Body() };
        var txtM2 = Txt(metrosCuadrados > 0 ? metrosCuadrados.ToString("N2") : "", 20);
        var txtGg = Txt(gastosGeneralesPct.ToString("N2"), 12);
        var txtUtil = Txt(utilidadPct.ToString("N2"), 12);
        var txtHerr = Txt(herramientasPct.ToString("N2"), 12);
        var txtMerma = Txt(mermasPct.ToString("N2"), 12);
        var txtRiesgo = Txt(riesgoPct.ToString("N2"), 12);
        var txtDesc = Txt(descuentoPct.ToString("N2"), 12);
        var txtIva = Txt(ivaPct.ToString("N2"), 12);
        var chkIva = new CheckBox { Dock = DockStyle.Fill, Text = "Incluir IVA dentro del total venta", Checked = incluirIvaEnTotal, ForeColor = AppTheme.TextDark, Font = AppTheme.Fonts.Body() };
        var cboApuMode = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, Font = AppTheme.Fonts.Body() };
        cboApuMode.Items.AddRange(new object[]
        {
            ApuModeLabel(BudgetApuMode.CubicacionManda),
            ApuModeLabel(BudgetApuMode.ApuManda),
            ApuModeLabel(BudgetApuMode.CubicacionMasApuComplementarios),
            ApuModeLabel(BudgetApuMode.Manual)
        });
        cboApuMode.SelectedItem = ApuModeLabel(apuCostingMode);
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
        string cleanedCliente = currentClientName;
        string cleanedUbicacion = currentLocation;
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

            decimal uf = ParseDecimal(txtUf.Text);
            decimal usd = ParseDecimal(txtUsd.Text);
            decimal m2 = ParseDecimal(txtM2.Text);
            decimal gg = ParseDecimal(txtGg.Text);
            decimal util = ParseDecimal(txtUtil.Text);
            decimal herr = ParseDecimal(txtHerr.Text);
            decimal merma = ParseDecimal(txtMerma.Text);
            decimal riesgo = ParseDecimal(txtRiesgo.Text);
            decimal desc = ParseDecimal(txtDesc.Text);
            decimal iva = ParseDecimal(txtIva.Text);

            if (uf < 0) errors.Add("Valor UF en CLP: no puede ser negativo.");
            if (usd < 0) errors.Add("Dólar observado CLP: no puede ser negativo.");
            if (NormalizeProjectCurrency(Convert.ToString(cboMoneda.SelectedItem)) == "CLP" && uf <= 0) errors.Add("Para presupuestar en CLP debes indicar el valor UF en CLP.");
            if (NormalizeProjectCurrency(Convert.ToString(cboMoneda.SelectedItem)) == "USD" && (uf <= 0 || usd <= 0)) errors.Add("Para presupuestar en USD debes indicar UF en CLP y dólar observado CLP.");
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
        var ok = ActionButton("Guardar", AppTheme.Navy, Color.White, 110);
        var cancel = ActionButton("Cancelar", Color.White, AppTheme.Navy, 110);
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
        ApplyReadableTextLayoutTo(form);

        if (form.ShowDialog(this) != DialogResult.OK) return;

        PushUndoPoint("Editar datos del proyecto");

        currentProjectName = cleanedNombre;
        currentClientName = cleanedCliente;
        try { ClientCrmStore.UpsertClientName(currentClientName); } catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[PE] Proyecto: guardar cliente en CRM: {ex.Message}"); }
        currentLocation = cleanedUbicacion;
        currentUserName = cleanedUsuario;
        currentUserRole = cleanedRol;
        valorUfClp = ParseDecimal(txtUf.Text);
        projectCurrency = NormalizeProjectCurrency(Convert.ToString(cboMoneda.SelectedItem));
        tipoCambioUsdClp = ParseDecimal(txtUsd.Text);
        autoActualizarIndicadores = chkAuto.Checked;
        metrosCuadrados = ParseDecimal(txtM2.Text);
        gastosGeneralesPct = ParseDecimal(txtGg.Text);
        utilidadPct = ParseDecimal(txtUtil.Text);
        herramientasPct = ParseDecimal(txtHerr.Text);
        mermasPct = ParseDecimal(txtMerma.Text);
        riesgoPct = ParseDecimal(txtRiesgo.Text);
        descuentoPct = ParseDecimal(txtDesc.Text);
        ivaPct = ParseDecimal(txtIva.Text);
        incluirIvaEnTotal = chkIva.Checked;
        apuCostingMode = ParseApuModeLabel(Convert.ToString(cboApuMode.SelectedItem));
        if (gastosGeneralesPct < 0) gastosGeneralesPct = 0;
        if (utilidadPct < 0) utilidadPct = 0;
        if (herramientasPct < 0) herramientasPct = 0;
        if (mermasPct < 0) mermasPct = 0;
        if (riesgoPct < 0) riesgoPct = 0;
        if (descuentoPct < 0) descuentoPct = 0;
        if (ivaPct < 0) ivaPct = 0;
        projectModifiedAt = DateTime.Now;
        SyncCurrentProjectToCrm();
        MarkProjectDirty();

        RefreshChrome();

        ClearWorkspaceControls();
        if (currentPage == "Proyecto") pageRenderers.RenderOrDefault(NavigationPage.Proyecto);
        else if (currentPage == "Dashboard") pageRenderers.RenderOrDefault(NavigationPage.Dashboard);
        else if (currentPage == "HojaCosto") pageRenderers.RenderOrDefault(NavigationPage.HojaCosto);
        else if (currentPage == "Exportar") pageRenderers.RenderOrDefault(NavigationPage.Exportar);
        status.Text = "Datos del proyecto actualizados.";
    }

    private void UpdateAutoSaveStatusBar()
    {
        try
        {
            if (modernStatusBar == null) return;

            if (hasUnsavedChanges)
            {
                modernStatusBar.UpdateAutoSaveStatus(
                    "Sin guardar",
                    Color.FromArgb(255, 248, 225),
                    AppTheme.Orange,
                    Color.FromArgb(115, 82, 0),
                    animatePulse: true);
                return;
            }

            // Usa el más reciente entre guardado JSON y guardado SQLite.
            DateTime bestSaved = lastSQLiteSaveAt > lastAutoSaveAt ? lastSQLiteSaveAt : lastAutoSaveAt;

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

    private void ShowBudgetStatusMenu(Control anchor)
    {
        var menu = new ContextMenuStrip { ShowImageMargin = false };

        foreach (string label in FormalBudgetStatuses())
        {
            var item = new ToolStripMenuItem(label);
            item.Font = AppTheme.Fonts.Body(string.Equals(NormalizeBudgetStatus(label), currentBudgetStatus, StringComparison.OrdinalIgnoreCase) ? FontStyle.Bold : FontStyle.Regular);
            item.Click += (_, _) => ChangeBudgetStatusWithDialog(label);
            menu.Items.Add(item);
        }

        menu.Items.Add(new ToolStripSeparator());
        var history = new ToolStripMenuItem("Ver historial de estados...");
        history.Click += (_, _) => ShowBudgetStatusHistoryDialog();
        menu.Items.Add(history);

        menu.Show(anchor, new Point(0, anchor.Height));
    }

    private static string[] FormalBudgetStatuses()
        => BudgetWorkflowStatusService.Statuses.ToArray();

    private string NormalizeBudgetStatus(string status)
        => BudgetWorkflowStatusService.Normalize(status);

    private string RemoveAccents(string text)
    {
        string normalized = text.Normalize(System.Text.NormalizationForm.FormD);
        var chars = normalized
            .Where(c => System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark)
            .ToArray();
        return new string(chars).Normalize(System.Text.NormalizationForm.FormC);
    }

    private void SetBudgetWorkflowStatus(string status, bool markDirty)
        => SetBudgetWorkflowStatus(status, markDirty, addHistory: false, note: "");

    private void SetBudgetWorkflowStatus(string status, bool markDirty, bool addHistory, string note)
    {
        var transition = BudgetWorkflowStatusService.TryApplyTransition(
            ProjectInfo,
            status,
            UserDisplayName(),
            note,
            addHistory,
            enforceTransitions: addHistory);

        if (!transition.Ok)
        {
            if (this.status != null && !this.status.IsDisposed) this.status.Text = transition.Message;
            MessageBox.Show(transition.Message, "Estado del presupuesto", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        currentBudgetStatus = transition.NextStatus;

        if (markDirty)
            MarkProjectDirty("project_info");

        UpdateBudgetStatusBar();
        if (this.status != null && !this.status.IsDisposed) this.status.Text = $"{transition.Message} · {ProjectTitle()}";
    }

    private void UpdateBudgetStatusBar()
    {
        try
        {
            if (modernStatusBar != null)
            {
                modernStatusBar.UpdateBudgetStatus(currentBudgetStatus);
                string savedState = hasUnsavedChanges ? "sin guardar" : "guardado";
                var totals = GetProjectTotals();
                modernStatusBar.UpdateBudgetLabel($"Total {totals.Total:N3} UF · {savedState}");
            }

            UpdateAutoSaveStatusBar();
        }
        catch
        {
        }
    }

    private void HandleNavBarKpiEdit(object? sender, AppNavKpiEditArgs args)
    {
        switch (args.Field)
        {
            case "Estado":
                ShowBudgetStatusMenu(args.Anchor);
                break;
            case "ValorUf":
                InlineEditDecimal(args.Anchor, args.Title, valorUfClp, v => valorUfClp = v);
                break;
            case "GG":
                InlineEditDecimal(args.Anchor, args.Title, gastosGeneralesPct, v => gastosGeneralesPct = v);
                break;
            case "Utilidad":
                InlineEditDecimal(args.Anchor, args.Title, utilidadPct, v => utilidadPct = v);
                break;
        }
    }

    private void UpdateNavBarData()
    {
        if (appNavigationBar == null) return;
        try
        {
            var cost = GetCachedBudgetCostBreakdown();
            appNavigationBar.UpdateKpis(cost.TotalVentaUf, cost.CostoDirectoUf, cost.MargenRealPct);
        }
        catch { appNavigationBar.UpdateKpis(0, 0, 0); }
        appNavigationBar.UpdateProjectParams(
            currentBudgetStatus,
            valorUfClp,
            gastosGeneralesPct,
            utilidadPct,
            ActiveVersionLabel());
    }

    private string ActiveVersionLabel()
    {
        try
        {
            var v = BudgetVersions.FirstOrDefault(x => string.Equals(x.Id, activeBudgetVersionId, StringComparison.OrdinalIgnoreCase));
            if (v != null) return string.IsNullOrWhiteSpace(v.Codigo) ? v.Nombre : v.Codigo;
            return BudgetVersions.Count > 0 ? "Base" : "Única";
        }
        catch { return "Única"; }
    }

    // Editor inline de un valor decimal anclado al chip que se hizo clic.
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
        var ok = ActionButton("OK", AppTheme.Navy, Color.White, 56);
        ok.SetBounds(158, 27, 54, 26);
        ok.DialogResult = DialogResult.OK;
        pop.Controls.AddRange(new Control[] { lbl, tb, ok });
        pop.AcceptButton = ok;
        try { pop.Location = anchor.PointToScreen(new Point(0, anchor.Height + 2)); } catch { }
        tb.SelectAll();
        if (pop.ShowDialog(this) != DialogResult.OK) return;

        decimal v = ParseDecimal(tb.Text);
        if (v < 0) v = 0;
        apply(v);
        projectModifiedAt = DateTime.Now;
        MarkProjectDirty();
        InvalidateBudgetCalculationCache("parámetros barra superior");
        RefreshChrome();
        UpdateModernStatusBar("Parámetro actualizado", title);
    }

    private void RecalculateBudgetNow()
    {
        InvalidateBudgetCalculationCache("recálculo manual");
        try { _ = GetCachedBudgetCostBreakdown(); } catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"[PE] Shell: recálculo manual de presupuesto: {ex.Message}"); }
        RefreshChrome();
        UpdateModernStatusBar("Recalculado", "Presupuesto actualizado");
    }

}
