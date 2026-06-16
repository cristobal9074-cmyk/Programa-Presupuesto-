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
            BuildCustomTitleBar();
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
        BuildCustomTitleBar();
        BuildPageHeader();
        BuildSidebar();
        if (target == "Cubicacion")
            ShowCubicacion();
        else
            ShowDashboard();
    }


    private ProjectFileData CreateProjectSnapshot()
    {
        projectModifiedAt = DateTime.Now;
        EnsureBudgetStatusHistoryInitialized();

        return new ProjectFileData
        {
            Proyecto = new ProjectInfoRow
            {
                Nombre = AppTextValidator.NormalizeText(ProjectTitle(), "Proyecto sin nombre", 80),
                Cliente = AppTextValidator.NormalizeText(currentClientName, "Cliente sin nombre", 80),
                UsuarioNombre = AppTextValidator.NormalizeText(UserDisplayName(), Environment.UserName, 60),
                UsuarioRol = AppTextValidator.NormalizeText(UserRole(), "Usuario", 50),
                Ubicacion = AppTextValidator.NormalizeText(currentLocation, "Sin ubicación", 120),
                FechaCreacion = projectCreatedAt,
                FechaModificacion = projectModifiedAt,
                ValorUfClp = valorUfClp,
                MonedaPresupuesto = projectCurrency,
                TipoCambioUsdClp = tipoCambioUsdClp,
                FechaTipoCambio = fechaTipoCambio,
                AutoActualizarIndicadores = autoActualizarIndicadores,
                EstadoPresupuesto = currentBudgetStatus,
                HistorialEstados = BudgetStatusHistory.ToList(),
                GastosGeneralesPct = gastosGeneralesPct,
                UtilidadPct = utilidadPct,
                HerramientasPct = herramientasPct,
                MermasPct = mermasPct,
                ApuCostingMode = apuCostingMode.ToString(),
                RiesgoPct = riesgoPct,
                DescuentoPct = descuentoPct,
                IvaPct = ivaPct,
                IncluirIvaEnTotal = incluirIvaEnTotal,
                MetrosCuadrados = metrosCuadrados,
                Variables = projectVariables.ToDictionary(x => x.Key, x => x.Value, StringComparer.OrdinalIgnoreCase),
                OfertaPdf = CloneOfferPdfSettings(offerPdfSettings),
                CubicacionCellComments = CubicacionCellComments.ToList(),
                LastSQLiteSavedAt = projectSession.LastSQLiteSavedAt,
                TechnicalValidationRules = TechnicalValidationRules.ToList(),
                RealCosts = RealCosts.ToList(),
                PartidaWorkflow = PartidaWorkflow.ToList(),
                PartidaTimeline = PartidaTimeline.ToList(),
                ProactiveAlertRules = ProactiveAlertRules.ToList(),
                LaborDaySettings = LaborDaySettings,
                PriceExpiryWarningDays = ProjectInfo.PriceExpiryWarningDays <= 0 ? 150 : ProjectInfo.PriceExpiryWarningDays,
                PriceExpiryCriticalDays = ProjectInfo.PriceExpiryCriticalDays <= 0 ? 180 : ProjectInfo.PriceExpiryCriticalDays
            },
            Itemizado = Itemizado.ToList(),
            Materiales = Materiales.ToList(),
            Cubicacion = Cubicacion.ToList(),
            Plantillas = Plantillas.ToList(),
            QtyHeadersByItem = qtyHeadersByItem.ToDictionary(x => x.Key, x => x.Value),
            Zonas = ZonasProyecto.Select(z => new ZonaProyecto { Id = z.Id, Nombre = z.Nombre, Orden = z.Orden, Activa = z.Activa }).ToList(),
            Mediciones = Mediciones.ToList(),
            Calculadora = GetCalculadoraSnapshot(),
            Versiones = BudgetVersions.ToList(),
            Apus = Apus.ToList(),
            OrdenesCambio = OrdenesCambio.ToList(),
            ActiveVersionId = activeBudgetVersionId
        };
    }


    private void ApplyProjectSnapshot(ProjectFileData data)
    {
        Itemizado.Clear();
        Materiales.Clear();
        Cubicacion.Clear();
        Plantillas.Clear();
        BudgetVersions.Clear();
        Apus.Clear();
        BudgetStatusHistory.Clear();
        CubicacionCellComments.Clear();
        TechnicalValidationRules.Clear();
        RealCosts.Clear();
        PartidaWorkflow.Clear();
        PartidaTimeline.Clear();
        ProactiveAlertRules.Clear();
        OrdenesCambio.Clear();
        qtyHeadersByItem.Clear();
        projectVariables.Clear();
        offerPdfSettings = new OfferPdfSettings();

        if (data.Itemizado != null) Itemizado.AddRange(data.Itemizado);
        if (data.Materiales != null) Materiales.AddRange(data.Materiales);
        if (data.Cubicacion != null) Cubicacion.AddRange(data.Cubicacion);
        if (data.Plantillas != null) Plantillas.AddRange(data.Plantillas);
        if (data.Versiones != null) BudgetVersions.AddRange(data.Versiones);
        if (data.Apus != null) Apus.AddRange(data.Apus);
        if (data.OrdenesCambio != null) OrdenesCambio.AddRange(data.OrdenesCambio);
        if (data.QtyHeadersByItem != null)
        {
            foreach (var kv in data.QtyHeadersByItem)
                qtyHeadersByItem[kv.Key] = kv.Value ?? Array.Empty<string>();
        }

        ZonasProyecto.Clear();
        if (data.Zonas != null && data.Zonas.Count > 0)
        {
            ZonasProyecto.AddRange(data.Zonas);
        }
        else
        {
            MigrateQtyHeadersToZonas();
        }

        Mediciones.Clear();
        if (data.Mediciones != null)
            Mediciones.AddRange(data.Mediciones);

        if (data.Proyecto != null)
        {
            currentProjectName = AppTextValidator.NormalizeText(data.Proyecto.Nombre, "Proyecto sin nombre", 80);
            currentClientName = AppTextValidator.NormalizeText(data.Proyecto.Cliente, "Cliente sin nombre", 80);
            currentLocation = AppTextValidator.NormalizeText(data.Proyecto.Ubicacion, "Sin ubicación", 120);
            currentUserName = AppTextValidator.NormalizeText(data.Proyecto.UsuarioNombre, Environment.UserName, 60);
            currentUserRole = AppTextValidator.NormalizeText(data.Proyecto.UsuarioRol, "Usuario", 50);
            projectCreatedAt = data.Proyecto.FechaCreacion == default ? DateTime.Now : data.Proyecto.FechaCreacion;
            projectModifiedAt = data.Proyecto.FechaModificacion == default ? DateTime.Now : data.Proyecto.FechaModificacion;
            valorUfClp = data.Proyecto.ValorUfClp;
            projectCurrency = NormalizeProjectCurrency(data.Proyecto.MonedaPresupuesto);
            tipoCambioUsdClp = data.Proyecto.TipoCambioUsdClp;
            fechaTipoCambio = data.Proyecto.FechaTipoCambio;
            autoActualizarIndicadores = data.Proyecto.AutoActualizarIndicadores;
            currentBudgetStatus = NormalizeBudgetStatus(data.Proyecto.EstadoPresupuesto);
            if (data.Proyecto.HistorialEstados != null)
            {
                foreach (var row in data.Proyecto.HistorialEstados)
                {
                    if (row != null) BudgetStatusHistory.Add(row);
                }
            }
            EnsureBudgetStatusHistoryInitialized();
            gastosGeneralesPct = data.Proyecto.GastosGeneralesPct <= 0 ? 14m : data.Proyecto.GastosGeneralesPct;
            utilidadPct = data.Proyecto.UtilidadPct <= 0 ? 18m : data.Proyecto.UtilidadPct;
            herramientasPct = data.Proyecto.HerramientasPct;
            mermasPct = data.Proyecto.MermasPct;
            apuCostingMode = BudgetSettings.ParseApuMode(data.Proyecto.ApuCostingMode);
            riesgoPct = data.Proyecto.RiesgoPct;
            descuentoPct = data.Proyecto.DescuentoPct;
            ivaPct = data.Proyecto.IvaPct <= 0 ? 19m : data.Proyecto.IvaPct;
            incluirIvaEnTotal = data.Proyecto.IncluirIvaEnTotal;
            metrosCuadrados = data.Proyecto.MetrosCuadrados;
            offerPdfSettings = CloneOfferPdfSettings(data.Proyecto.OfertaPdf ?? new OfferPdfSettings());
            EnsureDefaultOfferPdfData();
            if (data.Proyecto.CubicacionCellComments != null)
            {
                foreach (var comment in data.Proyecto.CubicacionCellComments)
                    if (comment != null) CubicacionCellComments.Add(comment);
            }
            if (data.Proyecto.TechnicalValidationRules != null)
            {
                foreach (var rule in data.Proyecto.TechnicalValidationRules)
                    if (rule != null) TechnicalValidationRules.Add(rule);
            }
            if (data.Proyecto.RealCosts != null)
            {
                foreach (var realCost in data.Proyecto.RealCosts)
                    if (realCost != null) RealCosts.Add(realCost);
            }
            if (data.Proyecto.PartidaWorkflow != null)
            {
                foreach (var workflow in data.Proyecto.PartidaWorkflow)
                    if (workflow != null) PartidaWorkflow.Add(workflow);
            }
            if (data.Proyecto.PartidaTimeline != null)
            {
                foreach (var change in data.Proyecto.PartidaTimeline)
                    if (change != null) PartidaTimeline.Add(change);
            }
            if (data.Proyecto.ProactiveAlertRules != null)
            {
                foreach (var rule in data.Proyecto.ProactiveAlertRules)
                    if (rule != null) ProactiveAlertRules.Add(rule);
            }
            if (data.Proyecto.LaborDaySettings != null)
            {
                LaborDaySettings.HorasPorJornada = data.Proyecto.LaborDaySettings.HorasPorJornada <= 0 ? 8m : data.Proyecto.LaborDaySettings.HorasPorJornada;
                LaborDaySettings.DiasPorSemana = data.Proyecto.LaborDaySettings.DiasPorSemana <= 0 ? 5m : data.Proyecto.LaborDaySettings.DiasPorSemana;
                LaborDaySettings.FactorProductividad = data.Proyecto.LaborDaySettings.FactorProductividad <= 0 ? 1m : data.Proyecto.LaborDaySettings.FactorProductividad;
                LaborDaySettings.ValorJornadaUf = data.Proyecto.LaborDaySettings.ValorJornadaUf;
                LaborDaySettings.CuadrillaDefault = string.IsNullOrWhiteSpace(data.Proyecto.LaborDaySettings.CuadrillaDefault) ? "1 maestro + 1 ayudante" : data.Proyecto.LaborDaySettings.CuadrillaDefault;
            }
            ProjectInfo.PriceExpiryWarningDays = data.Proyecto.PriceExpiryWarningDays <= 0 ? 150 : data.Proyecto.PriceExpiryWarningDays;
            ProjectInfo.PriceExpiryCriticalDays = data.Proyecto.PriceExpiryCriticalDays <= 0 ? 180 : data.Proyecto.PriceExpiryCriticalDays;
            if (data.Proyecto.Variables != null)
            {
                foreach (var kv in data.Proyecto.Variables)
                {
                    if (QuantityFormulaService.IsValidVariableName(kv.Key))
                        projectVariables[QuantityFormulaService.NormalizeVariableName(kv.Key)] = kv.Value;
                }
            }
        }

        LoadCalculadoraSnapshot(data.Calculadora);
        activeBudgetVersionId = data.ActiveVersionId ?? "";
        if (!string.IsNullOrWhiteSpace(activeBudgetVersionId) && !BudgetVersions.Any(v => v.Id == activeBudgetVersionId))
            activeBudgetVersionId = BudgetVersions.FirstOrDefault()?.Id ?? "";

        currentItemId = Itemizado.FirstOrDefault(x => !x.EsTitulo)?.Id ?? "";
        currentTemplate = Plantillas.FirstOrDefault()?.Nombre ?? "";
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
            Size = new Size(900, 860),
            MinimumSize = new Size(860, 720),
            AutoScaleMode = AutoScaleMode.Dpi,
            AutoScroll = true,
            MinimizeBox = false,
            MaximizeBox = false,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            BackColor = Color.White
        };

        var table = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 21,
            Padding = AppTheme.Pad(AppTheme.SpaceMD),
            BackColor = Color.White
        };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, AppTheme.FormLabelColumnWidth));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (int i = 0; i < 19; i++) table.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
        table.RowStyles.Add(new RowStyle(SizeType.Absolute, 86));
        table.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));
        form.Controls.Add(table);

        TextBox Txt(string value, int maxLength) => new MaterialTextBox
        {
            Dock = DockStyle.Fill,
            Text = value,
            BorderStyle = BorderStyle.None,
            MaxLength = maxLength
        };
        Label Lbl(string text) => new Label { Dock = DockStyle.Fill, Text = text, TextAlign = ContentAlignment.MiddleLeft, ForeColor = AppTheme.TextDark, Font = AppTheme.Fonts.Body(FontStyle.Bold), AutoEllipsis = false, UseMnemonic = false, Padding = AppTheme.Pad(0, 0, AppTheme.SpaceSM, 0) };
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

        (string label, Control box)[] rows =
        {
            ("Nombre proyecto", txtNombre),
            ("Cliente", txtCliente),
            ("Ubicación", txtUbicacion),
            ("Usuario", txtUsuario),
            ("Cargo / rol", txtRol),
            ("Valor UF en CLP", txtUf),
            ("Moneda presupuesto", cboMoneda),
            ("Dólar observado CLP", txtUsd),
            ("Indicadores", chkAuto),
            ("m² construidos", txtM2),
            ("Gastos generales %", txtGg),
            ("Utilidad / margen %", txtUtil),
            ("Herramientas %", txtHerr),
            ("Mermas %", txtMerma),
            ("Riesgo / imprevistos %", txtRiesgo),
            ("Descuento %", txtDesc),
            ("IVA %", txtIva),
            ("Total con IVA", chkIva),
            ("Política Cubicación/APU", cboApuMode)
        };

        for (int i = 0; i < rows.Length; i++)
        {
            table.Controls.Add(Lbl(rows[i].label), 0, i);
            table.Controls.Add(rows[i].box, 1, i);
        }

        var help = new Label
        {
            Dock = DockStyle.Fill,
            Text = "Validación activa: nombre del proyecto máximo 80 caracteres y compatible con nombres de archivo. Cliente, usuario y cargo tienen largo máximo. No se permiten saltos de línea ni caracteres invisibles.",
            ForeColor = AppTheme.Muted,
            Font = AppTheme.Fonts.BodySmall(),
            Padding = AppTheme.Pad(0, 4, 0, 0)
        };
        table.Controls.Add(help, 0, 19);
        table.SetColumnSpan(help, 2);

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

        foreach (var row in rows)
        {
            if (row.box is TextBox tb) tb.TextChanged += (_, _) => ValidateDialog(showMessage: false);
            else if (row.box is ComboBox cb)
            {
                cb.SelectedIndexChanged += (_, _) => ValidateDialog(showMessage: false);
                cb.TextChanged += (_, _) => ValidateDialog(showMessage: false);
            }
            else if (row.box is CheckBox ch) ch.CheckedChanged += (_, _) => ValidateDialog(showMessage: false);
        }

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, Height = 52, FlowDirection = FlowDirection.RightToLeft, BackColor = Color.White, WrapContents = false, Padding = AppTheme.Pad(0, AppTheme.SpaceSM, 0, 0) };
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
        table.Controls.Add(buttons, 0, 20);
        table.SetColumnSpan(buttons, 2);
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
        if (ivaPct <= 0) ivaPct = 19m;
        projectModifiedAt = DateTime.Now;
        SyncCurrentProjectToCrm();
        MarkProjectDirty();

        RefreshChrome();

        ClearWorkspaceControls();
        if (currentPage == "Proyecto") ShowProyecto();
        else if (currentPage == "Dashboard") ShowDashboard();
        else if (currentPage == "AnalisisPro") ShowAnalisisPro();
        else if (currentPage == "AnalisisLive") ShowAnalisisLiveCharts();
        else if (currentPage == "Sensibilidad") ShowSensibilidad();
        else if (currentPage == "HojaCosto") ShowHojaCosto();
        else if (currentPage == "Exportar") ShowExportar();
        status.Text = "Datos del proyecto actualizados.";
    }

}
