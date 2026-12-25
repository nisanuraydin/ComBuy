using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace ComBuy
{
    public partial class Form1 : Form, IHistoryPage
    {
        private readonly Recommendations.ProductRecommendationsControl recommendations =
            new Recommendations.ProductRecommendationsControl { Dock = DockStyle.Fill };

        object IHistoryPage.CaptureView() => recommendations.CaptureView();
        void IHistoryPage.RestoreView(object state) => recommendations.RestoreView(state);

        public Form1()
        {
            InitializeComponent();
            Controls.Add(recommendations);
        }
    }

    public partial class MainForm
    {
        // Keep the recommendation page registration with Salih's existing module host.
        protected override void OnLoad(EventArgs e)
        {
            RegisterPage("Ürün Önerileri", () => new Form1());
            base.OnLoad(e);
        }
    }
}
