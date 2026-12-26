using System.Collections.ObjectModel;
using AutoNexaAndroid.Models;
using AutoNexaAndroid.Services;
using Microsoft.Maui.Controls;

namespace AutoNexaAndroid.Pages
{
    // Tickets first; new-ticket form opens on demand; reply on detail page.
    public partial class SupportPage : ContentPage
    {
        private readonly ObservableCollection<TicketDto> tickets =
            new ObservableCollection<TicketDto>();
        private readonly BusyGuard guard = new BusyGuard();
        public SupportPage()
        {
            InitializeComponent(); Ui.ApplyLanguage(this);
            TicketsList.ItemsSource = tickets;
            CategoryPicker.SelectedIndex = 0;
        }
        protected override async void OnAppearing() { base.OnAppearing(); await Load(); }
        private async Task Load()
        {
            LoadingIndicator.IsRunning = LoadingIndicator.IsVisible = true;
            var (ok, message, data) = await ApiClient.Get<List<TicketDto>>("api/my/tickets");
            LoadingIndicator.IsRunning = LoadingIndicator.IsVisible = false;
            PullRefresh.IsRefreshing = false;
            tickets.Clear();
            if (data != null) foreach (var ticket in data) tickets.Add(ticket);
            Ui.SetStatus(StatusLabel, ok ? "" : message, StatusKind.Error);
        }
        private void OnNewTicketClicked(object sender, EventArgs e)
            => NewTicketLayout.IsVisible = !NewTicketLayout.IsVisible;
        private async void OnCreateTicketClicked(object sender, EventArgs e)
        {
            if (string.IsNullOrWhiteSpace(SubjectEntry.Text) ||
                string.IsNullOrWhiteSpace(MessageEditor.Text))
            { Ui.SetStatus(StatusLabel, "Enter subject and message.", StatusKind.Warning); return; }
            if (!guard.TryEnter()) return;
            try
            {
                var (ok, message, _) = await ApiClient.Post<MessageDto>("api/my/tickets", new
                {
                    subject = SubjectEntry.Text.Trim(),
                    message = MessageEditor.Text.Trim(),
                    category = CategoryPicker.SelectedItem?.ToString() ?? "General"
                });
                Ui.SetStatus(StatusLabel, message, ok ? StatusKind.Success : StatusKind.Error);
                if (ok)
                {
                    SubjectEntry.Text = ""; MessageEditor.Text = "";
                    NewTicketLayout.IsVisible = false;
                    await Load();
                }
            }
            finally { guard.Exit(); }
        }
        private async void OnTicketSelected(object sender, SelectionChangedEventArgs e)
        {
            if (e.CurrentSelection.FirstOrDefault() is TicketDto ticket)
            {
                ((CollectionView)sender).SelectedItem = null;
                await Navigation.PushAsync(new TicketDetailPage(ticket));
            }
        }
        private async void OnPullRefresh(object sender, EventArgs e) => await Load();
    }
}
