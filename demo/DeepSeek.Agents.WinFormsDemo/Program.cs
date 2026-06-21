namespace DeepSeek.Agents.WinFormsDemo;

static class Program
{
    /// <summary>
    ///  Точка входа в приложение.
    /// </summary>
    [STAThread]
    static void Main()
    {
        // Настройку приложения (например, high DPI или шрифт по умолчанию) см. https://aka.ms/applicationconfiguration.
        ApplicationConfiguration.Initialize();
        Application.Run(new Form1());
    }
}
