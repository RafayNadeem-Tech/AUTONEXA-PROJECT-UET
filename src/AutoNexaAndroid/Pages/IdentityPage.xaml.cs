using AutoNexaAndroid.Models;
using AutoNexaAndroid.Services;
using Microsoft.Maui.Controls;
namespace AutoNexaAndroid.Pages
{
    public partial class IdentityPage : ContentPage
    {
        public IdentityPage()
        {
            InitializeComponent(); Ui.ApplyLanguage(this);
            CnicInput.Attach(CnicEntry);
            StatusTextLabel.Text = ApiClient.CurrentUser?.IdentityText ?? "";
        }
        private async void OnSubmitClicked(object sender, EventArgs e)
        {
            if (!CnicInput.IsValid(CnicEntry.Text))
            { Ui.SetStatus(StatusLabel, CnicInput.ExampleMessage, StatusKind.Warning); return; }
            var (ok, message, _) = await ApiClient.Post<MessageDto>("api/my/cnic",
                new { cnic = CnicInput.Format(CnicEntry.Text) });
            Ui.SetStatus(StatusLabel, message, ok ? StatusKind.Success : StatusKind.Error);
            if (ok)
            {
                var (_, _, user) = await ApiClient.Get<UserDto>("api/auth/me");
                if (user != null)
                {
                    ApiClient.CurrentUser = user;
                    StatusTextLabel.Text = user.IdentityText;
                }
            }
        }
    }
}
