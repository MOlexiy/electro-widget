using System.Security;
using System.Windows.Forms;
using KyivElectroWidget.Core.Models;
using Microsoft.Win32;
using Windows.Data.Xml.Dom;
using Windows.UI.Notifications;

namespace KyivElectroWidget.App.Services;

public sealed class ToastNotificationService
{
    private readonly string _appUserModelId;
    private readonly string _providerDisplayName;
    private bool _aumidRegistered;

    public ToastNotificationService(string appUserModelId, string providerDisplayName)
    {
        _appUserModelId = appUserModelId;
        _providerDisplayName = providerDisplayName;
    }

    public void ShowScheduleChangeToast(ScheduleDiffResult diff, NotifyIcon? fallbackNotifyIcon = null)
    {
        if (!diff.HasChanges)
            return;

        string title = diff.Severity switch
        {
            ScheduleChangeSeverity.Improved => $"Черга {diff.SubQueue}: {diff.FormatHeadline()}",
            ScheduleChangeSeverity.Worsened => $"Черга {diff.SubQueue}: {diff.FormatHeadline()}",
            _ => $"Черга {diff.SubQueue}: графік оновлено"
        };

        string details = diff.FormatDetails();
        if (string.IsNullOrWhiteSpace(details))
        {
            details = "Оновлено розклад відключень на сьогодні.";
        }

        if (TryShowWinRtToast(title, details))
            return;

        // Fallback to Windows Notification Center via NotifyIcon balloon toast
        if (fallbackNotifyIcon is not null)
        {
            ToolTipIcon icon = diff.Severity == ScheduleChangeSeverity.Worsened
                ? ToolTipIcon.Warning
                : ToolTipIcon.Info;
            fallbackNotifyIcon.ShowBalloonTip(6000, title, details, icon);
        }
    }

    private bool TryShowWinRtToast(string title, string body)
    {
        try
        {
            EnsureAumidRegistered();

            string escapedTitle = SecurityElement.Escape(title) ?? string.Empty;
            string escapedBody = SecurityElement.Escape(body) ?? string.Empty;

            string toastXmlString = $"""
                <toast>
                  <visual>
                    <binding template="ToastGeneric">
                      <text>{escapedTitle}</text>
                      <text>{escapedBody}</text>
                    </binding>
                  </visual>
                </toast>
                """;

            var xmlDoc = new XmlDocument();
            xmlDoc.LoadXml(toastXmlString);

            var toast = new ToastNotification(xmlDoc);
            ToastNotificationManager.CreateToastNotifier(_appUserModelId).Show(toast);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private void EnsureAumidRegistered()
    {
        if (_aumidRegistered)
            return;

        string regPath = $@"Software\Classes\AppUserModelId\{_appUserModelId}";
        using var key = Registry.CurrentUser.CreateSubKey(regPath, writable: true);
        key?.SetValue("DisplayName", _providerDisplayName, RegistryValueKind.String);
        _aumidRegistered = true;
    }
}
