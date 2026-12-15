namespace SmartETicketing;

static class Program
{
    /// <summary>
    ///  The main entry point for the application.
    /// </summary>
    [STAThread]
    static void Main(string[] args)
    {
        // To customize application configuration such as set high DPI settings or default font,
        // see https://aka.ms/applicationconfiguration.
        ApplicationConfiguration.Initialize();

        if (!SmartETicketing.Data.DatabaseHelper.TestConnection(out string msg))
        {
            MessageBox.Show(msg);
            return;
        }

        // TEMPORARY test login until Sumaiya's LoginForm is ready (user IDs come from the seed data):
        //   dotnet run                  -> Ali Raza (Customer)
        //   dotnet run -- sara          -> Sara Ahmed (Customer)
        //   dotnet run -- manager1      -> Bilal Manager (Lahore Sports Events)
        //   dotnet run -- manager2      -> Nida Manager (Heritage Arts Productions)
        /*var (userId, fullName, role) = args.FirstOrDefault()?.ToLowerInvariant() switch
        {
            "sara"     => (8, "Sara Ahmed", "Customer"),
            "manager1" => (2, "Bilal Manager", "Company Manager"),
            "manager2" => (4, "Nida Manager", "Company Manager"),
            _          => (7, "Ali Raza", "Customer")
        };

        Application.Run(new SmartETicketing.Forms.MainMenuForm(userId, fullName, role));*/
        Application.Run(new LoginForm());
    }
}
