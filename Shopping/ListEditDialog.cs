using System;
using System.Drawing;
using System.Windows.Forms;

namespace ComBuy.Shopping
{
    /// <summary>Alışveriş listesi adı ve isteğe bağlı bütçe girişi için küçük modal pencere.</summary>
    internal sealed class ListEditDialog : Form
    {
        private readonly TextBox _nameBox;
        private readonly CheckBox _useBudget;
        private readonly NumericUpDown _budgetBox;
        private readonly Label _errorLabel;

        public ListEditDialog(string title, string listName, decimal? budget)
        {
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            Text = title;
            Font = new Font("Segoe UI", 9.5F);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(380, 222);
            BackColor = Color.White;

            var nameLabel = new Label { Text = "Liste adı", AutoSize = true, Location = new Point(16, 16) };
            _nameBox = new TextBox
            {
                Location = new Point(16, 38),
                Width = 346,
                MaxLength = ShoppingListRepository.MaxNameLength,
                Text = listName ?? string.Empty
            };

            _useBudget = new CheckBox
            {
                Text = "Bütçe belirle",
                AutoSize = true,
                Location = new Point(16, 76),
                Checked = budget.HasValue
            };
            _budgetBox = new NumericUpDown
            {
                Location = new Point(16, 102),
                Width = 180,
                DecimalPlaces = 2,
                ThousandsSeparator = true,
                Minimum = 0m,
                Maximum = ShoppingListRepository.MaxBudget,
                Increment = 50m,
                Enabled = budget.HasValue,
                Value = budget ?? 0m
            };
            var currency = new Label { Text = "TL", AutoSize = true, Location = new Point(202, 106) };
            _useBudget.CheckedChanged += (s, e) => _budgetBox.Enabled = _useBudget.Checked;

            _errorLabel = new Label
            {
                AutoSize = false,
                Location = new Point(16, 138),
                Size = new Size(346, 20),
                ForeColor = Color.FromArgb(185, 28, 28)
            };

            var ok = new Button
            {
                Text = "Kaydet",
                DialogResult = DialogResult.OK,
                Size = new Size(96, 32),
                Location = new Point(166, 174),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(0, 106, 97),
                ForeColor = Color.White
            };
            ok.FlatAppearance.BorderSize = 0;
            var cancel = new Button
            {
                Text = "Vazgeç",
                DialogResult = DialogResult.Cancel,
                Size = new Size(96, 32),
                Location = new Point(266, 174),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(234, 239, 246),
                ForeColor = Color.FromArgb(0, 40, 105)
            };
            cancel.FlatAppearance.BorderSize = 0;

            Controls.AddRange(new Control[] { nameLabel, _nameBox, _useBudget, _budgetBox, currency, _errorLabel, ok, cancel });
            var errors = new ErrorProvider(this) { BlinkStyle = ErrorBlinkStyle.NeverBlink };
            Disposed += (s, e) => errors.Dispose();
            _nameBox.TextChanged += (s, e) =>
            {
                if (ListName.Length == 0) return;
                errors.SetError(_nameBox, "");
                _errorLabel.Text = "";
            };
            FormClosing += (s, e) =>
            {
                if (DialogResult != DialogResult.OK || ListName.Length != 0) return;
                e.Cancel = true;
                _errorLabel.Text = "Liste adı boş olamaz.";
                errors.SetError(_nameBox, _errorLabel.Text);
                _nameBox.Focus();
            };
            AppSupport.TabOrder(this);
            AcceptButton = ok;
            CancelButton = cancel;
        }

        public string ListName
        {
            get { return _nameBox.Text.Trim(); }
        }

        public decimal? Budget
        {
            get { return _useBudget.Checked ? (decimal?)_budgetBox.Value : null; }
        }

    }
}
