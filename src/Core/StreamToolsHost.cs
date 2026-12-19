using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using StreamTools.Core.Theming;

namespace StreamTools.Core
{
    public static class StreamToolsHost
    {
        private static readonly object WindowLock = new object();
        private static Window window;
        private static bool opening;

        public static string DataFolder =>
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Data");

        /// <summary>
        /// Exposes the shared <see cref="ThemeEngine"/> so modules or external scripts can register
        /// custom <see cref="IThemeProvider"/>s or switch themes programmatically.
        /// </summary>
        public static ThemeEngine Theme => ThemeEngine.Instance;

        public static void OpenWindow(
            Func<string, ToolUser> findByLogin,
            Func<string, ToolUser> findById,
            Action<string> logError)
        {
            OpenWindow(findByLogin, findById, logError, null);
        }

        public static void OpenWindow(
            Func<string, ToolUser> findByLogin,
            Func<string, ToolUser> findById,
            Action<string> logError,
            Func<IList<ToolAction>> getActions)
        {
            lock (WindowLock)
            {
                if (opening) return;
                if (window != null)
                {
                    var existing = window;
                    var dispatcher = existing.Dispatcher;
                    if (dispatcher != null && !dispatcher.HasShutdownStarted && !dispatcher.HasShutdownFinished)
                    {
                        dispatcher.BeginInvoke((Action)(() =>
                        {
                            if (!existing.IsLoaded) return;
                            if (existing.WindowState == WindowState.Minimized)
                                existing.WindowState = WindowState.Normal;
                            existing.Activate();
                            existing.Topmost = true;
                            existing.Topmost = false;
                            existing.Focus();
                        }));
                    }
                    return;
                }
                opening = true;
            }

            var thread = new Thread(() =>
            {
                var dispatcher = Dispatcher.CurrentDispatcher;
                try
                {
                    ThemeEngine.Instance.Initialize(DataFolder);

                    var context = new ToolContext
                    {
                        DataFolder = DataFolder,
                        FindByLogin = findByLogin,
                        FindById = findById,
                        GetActions = getActions,
                        LogError = logError
                    };

                    var modules = DiscoverModules();
                    var mainWindow = new StreamToolsWindow(context, modules);

                    mainWindow.Loaded += (sender, e) =>
                    {
                        lock (WindowLock)
                        {
                            window = mainWindow;
                            opening = false;
                        }
                    };

                    mainWindow.Closed += (sender, e) =>
                    {
                        lock (WindowLock)
                        {
                            window = null;
                            opening = false;
                        }
                        dispatcher.BeginInvokeShutdown(DispatcherPriority.Background);
                    };

                    mainWindow.Show();
                    Dispatcher.Run();
                }
                catch (Exception ex)
                {
                    if (logError != null)
                        logError("[Stream Tools] " + ex);
                }
                finally
                {
                    lock (WindowLock)
                    {
                        window = null;
                        opening = false;
                    }
                }
            });
            thread.IsBackground = true;
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
        }

        public static IList<ToolAction> ReadActionsFromProxy(object cph)
        {
            var results = new List<ToolAction>();
            if (cph == null) return results;

            try
            {
                var method = FindParameterlessMethod(cph.GetType(), "GetActions");
                if (method == null) return results;

                var enumerable = method.Invoke(cph, null) as IEnumerable;
                if (enumerable == null) return results;

                foreach (var item in enumerable)
                {
                    if (item == null) continue;
                    var type = item.GetType();
                    string name = ReadStringProperty(type, item, "Name");
                    if (string.IsNullOrWhiteSpace(name)) continue;

                    string id = ReadStringProperty(type, item, "Id");
                    string group = ReadStringProperty(type, item, "Group");
                    bool enabled = ReadBoolProperty(type, item, "Enabled", true);
                    results.Add(new ToolAction(id, name, group, enabled));
                }
            }
            catch
            {
                // Fall back cleanly to Data/actions.json when GetActions is unavailable.
            }

            return results;
        }

        private static MethodInfo FindParameterlessMethod(Type type, string name)
        {
            const BindingFlags flags = BindingFlags.Public | BindingFlags.Instance;
            var method = type.GetMethod(name, flags, null, Type.EmptyTypes, null);
            if (method != null) return method;

            foreach (var iface in type.GetInterfaces())
            {
                method = iface.GetMethod(name, flags, null, Type.EmptyTypes, null);
                if (method != null) return method;
            }

            return null;
        }

        private static string ReadStringProperty(Type type, object instance, string propertyName)
        {
            var prop = type.GetProperty(propertyName, BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase);
            if (prop == null || !prop.CanRead) return "";
            var value = prop.GetValue(instance, null);
            return value == null ? "" : value.ToString();
        }

        private static bool ReadBoolProperty(Type type, object instance, string propertyName, bool fallback)
        {
            var prop = type.GetProperty(propertyName, BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase);
            if (prop == null || !prop.CanRead) return fallback;
            var value = prop.GetValue(instance, null);
            if (value is bool) return (bool)value;
            bool parsed;
            return value != null && bool.TryParse(value.ToString(), out parsed) ? parsed : fallback;
        }

        private static IEnumerable<IToolModule> DiscoverModules()
        {
            return Assembly.GetExecutingAssembly()
                .GetTypes()
                .Where(t => typeof(IToolModule).IsAssignableFrom(t) && !t.IsInterface && !t.IsAbstract)
                .Select(t => (IToolModule)Activator.CreateInstance(t))
                .OrderBy(m => m.Manifest != null ? (m.Manifest.Name ?? m.Title) : m.Title, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
    }
}
