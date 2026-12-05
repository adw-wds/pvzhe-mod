using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace PvzheRemote
{
    
    
    
    
    
    public partial class MainWindow
    {
        static NetWindow? _netWin;

        void ShowNet()
        {
            OpenNetWindow();
        }

        
        internal static void OpenNetWindow()
        {
            try
            {
                if (_netWin == null || !_netWin.IsLoaded)
                {
                    _netWin = new NetWindow();
                    _netWin.Show();
                }
                else
                {
                    _netWin.Activate();
                    if (_netWin.WindowState == WindowState.Minimized) _netWin.WindowState = WindowState.Normal;
                }
            }
            catch { }
        }
    }
}
