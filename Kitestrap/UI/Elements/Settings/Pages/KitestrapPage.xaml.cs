using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Bloxstrap.UI.ViewModels.Settings;

namespace Bloxstrap.UI.Elements.Settings.Pages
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
