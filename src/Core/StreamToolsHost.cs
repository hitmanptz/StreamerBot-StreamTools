using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

namespace StreamTools.Core
{
    public static class StreamToolsHost
    {
        private static readonly object WindowLock = new object();
        private static Form window;
        private static bool opening;

        public static string DataFolder =>
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Data", "PeterTTX_Data");

        public static void OpenWindow(
            Func<string, ToolUser> findByLogin,
            Func<string, ToolUser> findById,
            Action<string> logError)
        {
            lock (WindowLock)
            {
                if (opening) return;
                if (window != null)
                {
                    var existing = window;
                    if (!existing.IsDisposed && existing.IsHandleCreated)
                    {
                        existing.BeginInvoke((Action)(() =>
                        {
                            if (existing.IsDisposed) return;
                            existing.WindowState = FormWindowState.Normal;
                            existing.Activate();
                        }));
                    }
                    return;
                }
                opening = true;
            }

            var thread = new Thread(() =>
            {
                try
                {
                    var context = new ToolContext
                    {
                        DataFolder = DataFolder,
                        FindByLogin = findByLogin,
                        FindById = findById,
                        LogError = logError
                    };

                    var modules = DiscoverModules();
                    using (var form = new StreamToolsWindow(context, modules))
                    {
                        form.Shown += (sender, e) =>
                        {
                            lock (WindowLock) { window = form; opening = false; }
                        };
                        Application.Run(form);
                    }
                }
                catch (Exception ex)
                {
                    logError("[Stream Tools] " + ex);
                }
                finally
                {
                    lock (WindowLock) { window = null; opening = false; }
                }
            });
            thread.IsBackground = true;
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
        }

        private static IEnumerable<IToolModule> DiscoverModules()
        {
            return Assembly.GetExecutingAssembly()
                .GetTypes()
                .Where(t => typeof(IToolModule).IsAssignableFrom(t) && !t.IsInterface && !t.IsAbstract)
                .Select(t => (IToolModule)Activator.CreateInstance(t))
                .OrderBy(m => m.Manifest?.Name ?? m.Title, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
    }
}