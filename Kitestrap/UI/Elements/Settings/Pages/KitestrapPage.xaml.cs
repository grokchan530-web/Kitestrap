using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Kitestrap.UI.ViewModels.Settings;

namespace Kitestrap.UI.Elements.Settings.Pages
{
    /// <summary>
    /// Interaction logic for KitestrapPage.xaml
    /// </summary>
    public partial class KitestrapPage
    {
        public KitestrapPage()
        {
            DataContext = new KitestrapViewModel();
            InitializeComponent();
        }
    }
}
