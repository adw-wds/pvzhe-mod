using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace PvzheRemote
{
    /// <summary>联机分类：直接打开独立的联机窗口。
    ///
    /// ★ 2026-10-08 恢复：中继服务重新上线，入口从「暂停提供联机服务」通告改回真实入口。
    ///   当时停用的原因（活跃用户极少、服务器资源让给插件仓库）已不再适用。
    /// </summary>
    public partial class MainWindow
    {
        static NetWindow? _netWin;

        void ShowNet()
        {
            OpenNetWindow();
        }

        /// <summary>打开（或激活）联机独立窗口。</summary>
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
