using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using TwStock.Infrastructure.Persistence;
using TwStock.UI;

namespace TwStock.App;

/// <summary>
/// Opens the database before the window appears (REQ-STO-3). A corrupt or locked file shows its cause and lets the
/// user rebuild or retry (REQ-STO-8).
/// </summary>
internal static class DatabaseStartup
{
    /// <returns>False when the user chose not to continue.</returns>
    public static bool Run(IServiceProvider services)
    {
        var manager = services.GetRequiredService<DatabaseManager>();
        var text = services.GetRequiredService<IStringLocalizer<SharedResource>>();

        while (true)
        {
            var status = manager.InitializeAsync().GetAwaiter().GetResult();
            switch (status.State)
            {
                case DatabaseState.Ready:
                    return true;

                case DatabaseState.Corrupt:
                    var rebuild = MessageBox.Show(
                        Message(text["Db_Corrupt_Message"], status.Cause, manager.DatabasePath),
                        text["Db_Title"],
                        MessageBoxButtons.YesNo,
                        MessageBoxIcon.Error);
                    if (rebuild != DialogResult.Yes)
                    {
                        return false;
                    }

                    var moved = manager.RebuildAsync().GetAwaiter().GetResult();
                    MessageBox.Show(Message(text["Db_Rebuilt_Message"], moved), text["Db_Title"], MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return true;

                case DatabaseState.Locked:
                    var retry = MessageBox.Show(
                        Message(text["Db_Locked_Message"], status.Cause, manager.DatabasePath),
                        text["Db_Title"],
                        MessageBoxButtons.RetryCancel,
                        MessageBoxIcon.Warning);
                    if (retry != DialogResult.Retry)
                    {
                        return false;
                    }

                    break;
            }
        }
    }

    // Resource strings store line breaks as "\n" text so they survive the TSV tooling.
    private static string Message(string template, params object?[] args) =>
        string.Format(System.Globalization.CultureInfo.CurrentCulture, template.Replace("\\n", Environment.NewLine, StringComparison.Ordinal), args);
}
