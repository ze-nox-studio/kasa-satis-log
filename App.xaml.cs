using System;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Markup;

namespace SatisTakip;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            try
            {
                string baseDir = Path.GetDirectoryName(Environment.ProcessPath) ?? AppContext.BaseDirectory;
                string logDir = Path.Combine(baseDir, "Loglar", "SistemVerisi");
                Directory.CreateDirectory(logDir);
                File.AppendAllText(Path.Combine(logDir, "hata_kaydi.log"), $"[{DateTime.Now:O}] {args.ExceptionObject}{Environment.NewLine}");
            }
            catch { }
        };
        DispatcherUnhandledException += (_, args) =>
        {
            try
            {
                string baseDir = Path.GetDirectoryName(Environment.ProcessPath) ?? AppContext.BaseDirectory;
                string logDir = Path.Combine(baseDir, "Loglar", "SistemVerisi");
                Directory.CreateDirectory(logDir);
                File.AppendAllText(Path.Combine(logDir, "hata_kaydi.log"), $"[{DateTime.Now:O}] {args.Exception}{Environment.NewLine}");
                MessageBox.Show($"Beklenmeyen bir hata oluştu:\n{args.Exception.Message}", "Hata", MessageBoxButton.OK, MessageBoxImage.Error);
                args.Handled = true;
            }
            catch { }
        };

        var tr = new CultureInfo("tr-TR");
        Thread.CurrentThread.CurrentCulture = tr;
        Thread.CurrentThread.CurrentUICulture = tr;
        CultureInfo.DefaultThreadCurrentCulture = tr;
        CultureInfo.DefaultThreadCurrentUICulture = tr;

        FrameworkElement.LanguageProperty.OverrideMetadata(
            typeof(FrameworkElement),
            new FrameworkPropertyMetadata(XmlLanguage.GetLanguage(tr.IetfLanguageTag)));

        base.OnStartup(e);
    }
}
