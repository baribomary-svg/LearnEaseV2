namespace LearnEase
{
    internal static class Program
    {
        /// <summary>
        ///  The main entry point for the application.
        /// </summary>
        [STAThread]
        static void Main(string[] args)
        {
            if (args.Contains("--import-legacy-data", StringComparer.OrdinalIgnoreCase))
            {
                try
                {
                    AppServices.InitializeDatabase();
                    Environment.ExitCode = 0;
                }
                catch (Exception ex)
                {
                    Console.Error.WriteLine(ex.ToString());
                    Environment.ExitCode = 1;
                }
                return;
            }

            // To customize application configuration such as set high DPI settings or default font,
            // see https://aka.ms/applicationconfiguration.
            ApplicationConfiguration.Initialize();
            try
            {
                var loginForm = new Form1();
                loginForm.Show();
                Application.Run();
            }
            catch (TypeInitializationException ex)
            {
                var cause = ex.InnerException ?? ex;
                MessageBox.Show(
                    $"LearnEase could not initialize its SQL database. No database data was deleted.\n\n{cause.Message}",
                    "LearnEase database error",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
            catch (IOException ex)
            {
                MessageBox.Show(ex.Message, "LearnEase could not read its data", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            catch (UnauthorizedAccessException ex)
            {
                MessageBox.Show(ex.Message, "LearnEase could not read its data", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}