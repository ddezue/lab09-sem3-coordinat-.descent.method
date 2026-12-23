using System.Globalization;

namespace Descent;

internal static class Program
{
  [STAThread]
  private static void Main()
  {
    ApplicationConfiguration.Initialize();
    CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("ru-RU");
    Application.Run(new MainForm());
  }
}
