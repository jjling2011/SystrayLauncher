using SystrayLauncher.Langs;
using SystrayLauncher.Properties;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace SystrayLauncher.Services
{
    internal class NotifyIconSrv : IDisposable
    {
        NotifyIcon notifyIcon;
        CapsLockWatchSrv capsWatch;
        TrayIconFactory iconFactory;
        bool isDisposed = false;
        public static NotifyIconSrv Instance { get; private set; }

        public NotifyIconSrv() { }

        #region public methods
        public void Init()
        {
            Instance = this;

            iconFactory = new TrayIconFactory();
            capsWatch = new CapsLockWatchSrv();
            capsWatch.StateChanged += CapsWatch_StateChanged;
            capsWatch.DisplaySettingsChanged += CapsWatch_DisplaySettingsChanged;

            notifyIcon = CreateNotifyIcon();
            RefreshMenu();

            notifyIcon.MouseClick += (s, e) =>
            {
                if (e.Button == MouseButtons.Left)
                {
                    OpenShortcutsFolder();
                }
            };

            if (Settings.Default.IsWatchCapsLock)
            {
                StartCapsWatch();
            }
        }

        public void Dispose()
        {
            if (isDisposed)
            {
                return;
            }

            isDisposed = true;

            if (capsWatch != null)
            {
                capsWatch.Dispose();
                capsWatch = null;
            }

            if (iconFactory != null)
            {
                iconFactory.Dispose();
                iconFactory = null;
            }

            if (notifyIcon != null)
            {
                notifyIcon.Visible = false;
                notifyIcon.Icon = null;
                notifyIcon.Dispose();
                notifyIcon = null;
            }
        }
        #endregion

        #region caps lock watch
        private void StartCapsWatch()
        {
            if (capsWatch == null)
            {
                return;
            }

            capsWatch.Start();

            if (!capsWatch.IsWatching)
            {
                Settings.Default.IsWatchCapsLock = false;
                Settings.Default.Save();

                if (notifyIcon != null)
                {
                    notifyIcon.Icon = Properties.Resources.AppIcon;
                }

                RefreshMenu();
            }
        }

        private void StopCapsWatch()
        {
            if (capsWatch != null)
            {
                capsWatch.Stop();
            }

            if (notifyIcon != null)
            {
                notifyIcon.Icon = Properties.Resources.AppIcon;
            }

            if (iconFactory != null)
            {
                iconFactory.ClearCache();
            }
        }

        private void CapsWatch_StateChanged(object sender, CapsLockStateChangedEventArgs e)
        {
            if (!Settings.Default.IsWatchCapsLock)
            {
                return;
            }

            UpdateTrayIcon(e.CapsOn);
        }

        private void CapsWatch_DisplaySettingsChanged(object sender, EventArgs e)
        {
            if (notifyIcon != null)
            {
                notifyIcon.Icon = null;
            }

            if (iconFactory != null)
            {
                iconFactory.ClearCache();
            }

            if (Settings.Default.IsWatchCapsLock && capsWatch != null)
            {
                UpdateTrayIcon(capsWatch.CurrentCapsState);
            }
        }

        private void UpdateTrayIcon(bool capsOn)
        {
            if (notifyIcon == null || iconFactory == null)
            {
                return;
            }

            if (!Settings.Default.IsWatchCapsLock)
            {
                notifyIcon.Icon = Properties.Resources.AppIcon;
                return;
            }

            int size = SystemInformation.SmallIconSize.Width;
            notifyIcon.Icon = iconFactory.GetIcon(
                capsOn,
                Settings.Default.IsIconUseLightTheme,
                size);
        }
        #endregion

        #region private methods
        void RefreshMenu()
        {
            var menu = notifyIcon.ContextMenuStrip;
            menu.Items.Clear();
            GenerateShortCutMenu(menu);
            AppendBasicMenu(menu);
        }

        ToolStripMenuItem[] WalkThroughDir(string path)
        {
            var r = new List<ToolStripMenuItem>();
            foreach (string d in Directory.GetDirectories(path))
            {
                var items = WalkThroughDir(d);
                var name = d.Split('\\').Last();
                var icon = Properties.Resources.Folder_16x;
                r.Add(new ToolStripMenuItem(name, icon, items));
            }
            foreach (string f in Directory.GetFiles(path))
            {
                var name = f.Split('\\').Last();
                if (name.ToLower() == "desktop.ini")
                {
                    continue;
                }
                var icon = Icon.ExtractAssociatedIcon(f).ToBitmap();
                var item = new ToolStripMenuItem(name, icon, (s, e) =>
                {
                    try
                    {
                        Process.Start(f);
                    }
                    catch (Exception err)
                    {
                        var m = $"{I18N.StartProgFail}\n\n{I18N.Program}: {f}\n\n{I18N.Message}: {err}";
                        Utils.Misc.Warning(m);
                    }
                });
                r.Add(item);
            }
            return r.ToArray();
        }

        void GenerateShortCutMenu(ContextMenuStrip root)
        {
            var items = root.Items;
            var path = Datas.Consts.ShortcutsFolder;
            if (Directory.Exists(path))
            {
                items.AddRange(WalkThroughDir(path));
            }
        }

        NotifyIcon CreateNotifyIcon()
        {
            var ver = Utils.Misc.GetAssemblyVersion();
            var name = Properties.Resources.AppName;
            var title = $"{name} v{ver}";
            var ni = new NotifyIcon()
            {
                Visible = true,
                Text = title,

                // https://iconarchive.com/show/qetto-2-icons-by-ampeross/shortcut-icon.html
                Icon = Properties.Resources.AppIcon,

                BalloonTipText = title,
                ContextMenuStrip = new ContextMenuStrip(),
            };

            FixScaling(ni.ContextMenuStrip);
            return ni;
        }

        void FixScaling(ContextMenuStrip menu)
        {
            var s = Utils.Misc.CalcScreenScaling();
            if (s > 1)
            {
                var x = (int)(menu.ImageScalingSize.Width * s);
                var y = (int)(menu.ImageScalingSize.Height * s);
                menu.ImageScalingSize = new Size(x, y);
            }
        }

        void AppendBasicMenu(ContextMenuStrip root)
        {
            var items = root.Items;
            items.Add(new ToolStripSeparator());

            var menu = new ToolStripMenuItem(I18N.Tools, Properties.Resources.Property_16x, new ToolStripMenuItem[] {
                new ToolStripMenuItem(I18N.OpenShortcutsFolder, Properties.Resources.Shortcut_16x, (s, e) =>
                {
                    OpenShortcutsFolder();
                }),

                new ToolStripMenuItem(I18N.OpenStartupFolder, Properties.Resources.StartRemoteDebugger_16x, (s, e) =>
                {
                    Process.Start(@"shell:startup");
                }),

                new ToolStripMenuItem(I18N.RefreshMenu, Properties.Resources.QuickRefresh_16x, (s, e) =>
                {
                    RefreshMenu();
                }),

                new ToolStripMenuItem("GitHub",null,(s,e)=>{
                    var gh = Properties.Resources.GitHub;
                    var msg = $"{I18N.Open}: {gh}";
                    if (Utils.Misc.Confirm(msg))
                    {
                        Process.Start(gh);
                    }
                }),
            });

            var watchCapsItem = new ToolStripMenuItem(I18N.WatchCapsLock)
            {
                CheckOnClick = true,
                Checked = Settings.Default.IsWatchCapsLock
            };

            watchCapsItem.CheckedChanged += (s, e) =>
            {
                var item = (ToolStripMenuItem)s;

                Settings.Default.IsWatchCapsLock = item.Checked;
                Settings.Default.Save();

                if (item.Checked)
                {
                    StartCapsWatch();
                }
                else
                {
                    StopCapsWatch();
                }
            };

            var lightThemeItem = new ToolStripMenuItem(I18N.UseLightTheme)
            {
                CheckOnClick = true,
                Checked = Settings.Default.IsIconUseLightTheme
            };

            lightThemeItem.CheckedChanged += (s, e) =>
            {
                var item = (ToolStripMenuItem)s;

                Settings.Default.IsIconUseLightTheme = item.Checked;
                Settings.Default.Save();

                if (Settings.Default.IsWatchCapsLock && capsWatch != null)
                {
                    UpdateTrayIcon(capsWatch.CurrentCapsState);
                }
            };

            menu.DropDownItems.Add(watchCapsItem);
            menu.DropDownItems.Add(lightThemeItem);
            menu.DropDownItems.Add(new ToolStripSeparator());

            menu.DropDownItems.Add(new ToolStripMenuItem(I18N.Exit, Properties.Resources.CloseSolution_16x, (s, e) =>
            {
                if (Utils.Misc.Confirm(I18N.ExitApp))
                {
                    notifyIcon.Icon = null;
                    Application.Exit();
                }
            }));

            items.Add(menu);
        }

        private static void OpenShortcutsFolder()
        {
            var d = Datas.Consts.ShortcutsFolder;
            if (!Directory.Exists(d))
            {
                Directory.CreateDirectory(d);
            }
            Process.Start(d);
        }

        #endregion
    }
}