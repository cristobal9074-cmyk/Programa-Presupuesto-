using PresupuestoElectrico.WinForms.Composition;

namespace PresupuestoElectrico.WinForms.Pages
{
    public sealed class ItemizadoPage : IAppPageRenderer
    {
        private readonly IShellHost shellHost;
        private readonly IItemizadoPageService itemizadoService;
        private readonly ICurrencyConversionService currencyConversion;
        private readonly IValidationService validation;
        private DataGridView gridItemizado;

        public ItemizadoPage(
            IShellHost shellHost,
            IItemizadoPageService itemizadoService,
            ICurrencyConversionService currencyConversion,
            IValidationService validation)
        {
            this.shellHost = shellHost;
            this.itemizadoService = itemizadoService;
            this.currencyConversion = currencyConversion;
            this.validation = validation;
        }

        public void Render(Control container)
        {
            var card = CreateCard("Itemizado", "Importa, ordena y revisa partidas antes de cubicar");
            container.Controls.Add(card);

            var root = CreateRootPanel();
            card.Controls.Add(root);

            var actions = CreateActionPanel();
            root.Controls.Add(actions, 0, 0);

            gridItemizado = CreateGrid();
            root.Controls.Add(gridItemizado, 0, 1);

            SetupGridEventHandlers();
            LoadData();
        }

        private void LoadData()
        {
            var viewModel = itemizadoService.CreateItemizadoViewModel();
            BindGrid(viewModel);
        }

        private void BindGrid(ItemizadoViewModel viewModel)
        {
            gridItemizado.DataSource = viewModel.Itemizado;
            gridItemizado.Columns["Moneda"].DataPropertyName = "Moneda";
            gridItemizado.Columns["Item"].DataPropertyName = "Item";
            gridItemizado.Columns["Descripcion"].DataPropertyName = "Descripcion";
            gridItemizado.Columns["Cantidad"].DataPropertyName = "Cantidad";
            gridItemizado.Columns["Unidad"].DataPropertyName = "Unidad";
            gridItemizado.Columns["MonedaPresupuesto"].DataPropertyName = "MonedaPresupuesto";
            gridItemizado.Columns["PrecioUnitario"].DataPropertyName = "PrecioUnitario";
            gridItemizado.Columns["Total"].DataPropertyName = "Total";

            if (gridItemizado.Columns.Contains("Cubicar"))
            {
                gridItemizado.Columns["Cubicar"].DefaultCellStyle.BackColor = Color.LightGreen;
                gridItemizado.Columns["Cubicar"].DefaultCellStyle.SelectionBackColor = Color.DarkGreen;
                gridItemizado.Columns["Cubicar"].DefaultCellStyle.ForeColor = Color.DarkGreen;
                gridItemizado.Columns["Cubicar"].DefaultCellStyle.SelectionForeColor = Color.White;
            }
        }

        private void SetupGridEventHandlers()
        {
            gridItemizado.CellBeginEdit += (_, e) =>
            {
                if (e.ColumnIndex >= 0 && gridItemizado.Columns[e.ColumnIndex].Name != "Cubicar")
                    shellHost.PushUndoPoint("Editar itemizado", captureUiState: false);
            };
            gridItemizado.CellEndEdit += (_, _) => SaveItemizadoFromGrid();
            gridItemizado.CellContentClick += GridItemizado_CellContentClick;
            gridItemizado.CellDoubleClick += (_, e) =>
            {
                if (e.RowIndex >= 0)
                    GoToCubicacionFromItemizadoRow(e.RowIndex);
            };
            gridItemizado.MouseDown += GridItemizado_MouseDownForDragDrop;
            gridItemizado.MouseMove += GridItemizado_MouseMoveForDragDrop;
            gridItemizado.DragOver += GridItemizado_DragOver;
        }

        private Control CreateCard(string title, string subtitle)
        {
            var card = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = AppTheme.Panel,
                BorderStyle = BorderStyle.None,
                Margin = AppTheme.Pad(0),
                Padding = AppTheme.Pad(0)
            };

            var titleLabel = new Label
            {
                Text = title,
                Font = new Font("Segoe UI", 14, FontStyle.Bold),
                ForeColor = AppTheme.TextDark,
                Dock = DockStyle.Top,
                Height = 54,
                Padding = AppTheme.Pad(16, 0, 0, 0),
                TextAlign = ContentAlignment.MiddleLeft
            };

            var subtitleLabel = new Label
            {
                Text = subtitle,
                Font = new Font("Segoe UI", 10, FontStyle.Regular),
                ForeColor = AppTheme.TextDark,
                Dock = DockStyle.Top,
                Height = 20,
                Padding = AppTheme.Pad(16, 0, 0, 0),
                TextAlign = ContentAlignment.MiddleLeft
            };

            card.Controls.Add(subtitleLabel);
            card.Controls.Add(titleLabel);

            return card;
        }

        private TableLayoutPanel CreateRootPanel()
        {
            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                BackColor = AppTheme.Panel,
                Margin = AppTheme.Pad(0),
                Padding = AppTheme.Pad(0)
            };
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            return root;
        }

        private FlowLayoutPanel CreateActionPanel()
        {
            var actions = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                Height = 54,
                WrapContents = false,
                AutoScroll = true,
                BackColor = AppTheme.Panel,
                Padding = AppTheme.Pad(0, 8, 0, 8),
                Margin = AppTheme.Pad(0)
            };

            var importar = ActionButtonWithIcon("Importar", "", AppTheme.Green, Color.White, 114);
            var pegar = ActionButtonWithIcon("Pegar", "", AppTheme.Blue, Color.White, 90);
            var add = ActionButtonWithIcon("Partida", "", AppTheme.Navy, Color.White, 104);
            var titulo = ActionButtonWithIcon("Título", "", Color.White, AppTheme.Navy, 92);
            var otros = ActionButtonWithIcon("Otros", "", Color.White, AppTheme.Navy, 88);
            var sep1 = ToolbarSeparator();
            var up = ActionButtonWithIcon("Subir", "", Color.White, AppTheme.Navy, 80);
            var down = ActionButtonWithIcon("Bajar", "", Color.White, AppTheme.Navy, 80);
            var sep2 = ToolbarSeparator();
            var del = ActionButtonWithIcon("Eliminar", "", AppTheme.Red, Color.White, 100);
            var clear = ActionButtonWithIcon("Vaciar", "", Color.White, AppTheme.Red, 86);

            importar.Click += (_, _) => ImportItemizadoFromExcel();
            pegar.Click += (_, _) => PasteItemizadoFromClipboard();
            add.Click += (_, _) => AddAssistedPartidaFromDialog();
            titulo.Click += (_, _) => { shellHost.PushUndoPoint("Agregar titulo de itemizado"); AddTituloItemizado(); };
            otros.Click += (_, _) => { shellHost.PushUndoPoint("Agregar otros debajo"); AddItemizadoBelow("OTROS NO MENCIONADOS", "GL"); };
            up.Click += (_, _) => { shellHost.PushUndoPoint("Mover partida"); MoveItemizado(-1); };
            down.Click += (_, _) => { shellHost.PushUndoPoint("Mover partida"); MoveItemizado(1); };
            del.Click += (_, _) => { shellHost.PushUndoPoint("Eliminar partida"); DeleteItemizado(); };
            clear.Click += (_, _) => { shellHost.PushUndoPoint("Vaciar itemizado"); ClearItemizado(); };

            actions.Controls.AddRange(new Control[] { importar, pegar, add, titulo, otros, sep1, up, down, sep2, del, clear });
            return actions;
        }

        private DataGridView CreateGrid()
        {
            var grid = new DataGridView
            {
                Dock = DockStyle.Fill,
                AllowUserToAddRows = true,
                AllowDrop = true,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                ScrollBars = ScrollBars.Both,
                EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2
            };

            grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
            grid.Columns.AddRange(CreateGridColumns());

            return grid;
        }

        private DataGridViewColumn[] CreateGridColumns()
        {
            return new DataGridViewColumn[]
            {
                new DataGridViewTextBoxColumn { Name = "Moneda", HeaderText = "Moneda", ReadOnly = true, Width = 60 },
                new DataGridViewTextBoxColumn { Name = "Item", HeaderText = "Item", ReadOnly = true },
                new DataGridViewTextBoxColumn { Name = "Descripcion", HeaderText = "Descripción", ReadOnly = true },
                new DataGridViewTextBoxColumn { Name = "Cantidad", HeaderText = "Cantidad", ReadOnly = false, Width = 80 },
                new DataGridViewTextBoxColumn { Name = "Unidad", HeaderText = "Unidad", ReadOnly = true, Width = 80 },
                new DataGridViewTextBoxColumn { Name = "MonedaPresupuesto", HeaderText = "Moneda Presupuesto", ReadOnly = true, Width = 100 },
                new DataGridViewTextBoxColumn { Name = "PrecioUnitario", HeaderText = "Precio Unitario", ReadOnly = false, Width = 100 },
                new DataGridViewTextBoxColumn { Name = "Total", HeaderText = "Total", ReadOnly = true, Width = 100 },
                new DataGridViewButtonColumn { Name = "Cubicar", HeaderText = "", Text = "Cubicar", UseColumnTextForButtonValue = true, Width = 80 }
            };
        }

        // Event handlers and other methods would be implemented here
        private void GridItemizado_CellContentClick(object sender, DataGridViewCellEventArgs e) { }
        private void GridItemizado_MouseDownForDragDrop(object sender, MouseEventArgs e) { }
        private void GridItemizado_MouseMoveForDragDrop(object sender, MouseEventArgs e) { }
        private void GridItemizado_DragOver(object sender, DragEventArgs e) { }
        private void GoToCubicacionFromItemizadoRow(int rowIndex) { }
        private void ImportItemizadoFromExcel() { }
        private void PasteItemizadoFromClipboard() { }
        private void AddAssistedPartidaFromDialog() { }
        private void AddTituloItemizado() { }
        private void AddItemizadoBelow(string item, string moneda) { }
        private void MoveItemizado(int direction) { }
        private void DeleteItemizado() { }
        private void ClearItemizado() { }
        private void SaveItemizadoFromGrid() { }

        private Control ActionButtonWithIcon(string text, string icon, Color backColor, Color foreColor, int width)
        {
            var button = new Button
            {
                Text = text,
                Font = new Font("Segoe UI", 9, FontStyle.Regular),
                BackColor = backColor,
                ForeColor = foreColor,
                Width = width,
                Height = 32,
                FlatStyle = FlatStyle.Flat,
                Margin = AppTheme.Pad(4, 0, 4, 0)
            };

            button.FlatAppearance.BorderSize = 0;
            return button;
        }

        private Control ToolbarSeparator()
        {
            return new Label
            {
                Text = "|",
                ForeColor = AppTheme.TextDark,
                AutoSize = true,
                Margin = AppTheme.Pad(2, 0, 2, 0)
            };
        }
    }
}