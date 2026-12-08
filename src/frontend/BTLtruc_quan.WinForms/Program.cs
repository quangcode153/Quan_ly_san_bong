using BTLtruc_quan.WinForms.Forms;
using BTLtruc_quan.WinForms.Services.Network;

namespace BTLtruc_quan.WinForms;

static class Program
{
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();

        while (true)
        {
            using var loginForm = new LoginForm();
            if (loginForm.ShowDialog() != DialogResult.OK)
            {
                break;
            }

            using var mainForm = new MainForm();
            Application.Run(mainForm);

            if (!mainForm.IsLogoutRequested)
            {
                break;
            }

            UserSession.Clear();
        }
    }
}
