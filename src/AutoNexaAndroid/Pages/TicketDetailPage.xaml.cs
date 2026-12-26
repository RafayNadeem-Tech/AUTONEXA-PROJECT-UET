using AutoNexaAndroid.Models;
using AutoNexaAndroid.Services;
using Microsoft.Maui.Controls;

namespace AutoNexaAndroid.Pages
{
    public partial class TicketDetailPage : ContentPage
    {
        private readonly TicketDto ticket;
        private readonly BusyGuard guard = new BusyGuard();
        public TicketDetailPage(TicketDto ticket)
        {
            InitializeComponent(); Ui.ApplyLanguage(this);
            this.ticket = ticket;
            TitleLabel.Text = ticket.TitleText;
            StatusTextLabel.Text = ticket.StatusText;
            StatusTextLabel.TextColor = ticket.StatusColor;
            ThemeService.RegisterWeak(this, () => StatusTextLabel.TextColor = ticket.StatusColor);
            MessageLabel.Text = ticket.Message;
            RepliesLabel.Text = ticket.RepliesText;
        }
        private async void OnSendClicked(object sender, EventArgs e)
        {
            if (string.IsNullOrWhiteSpace(ReplyEditor.Text))
            { Ui.SetStatus(StatusLabel, "Type a reply first.", StatusKind.Warning); return; }
            if (!guard.TryEnter()) return;
            try
            {
                var (ok, message, _) = await ApiClient.Post<MessageDto>(
                    "api/tickets/" + ticket.TicketId + "/reply",
                    new { message = ReplyEditor.Text.Trim(), status = "Open" });
                Ui.SetStatus(StatusLabel, message, ok ? StatusKind.Success : StatusKind.Error);
                if (ok) await Navigation.PopAsync();
            }
            finally { guard.Exit(); }
        }
    }
}
