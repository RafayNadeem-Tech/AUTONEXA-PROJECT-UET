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
            StatusTextLabel.Text = ApiClient.CurrentUser?.IdentityText ?? "";
        }
        private async void OnSubmitClicked(object sender, EventArgs e)
        {
            var (ok, message, _) = await ApiClient.Post<MessageDto>("api/my/cnic",
                new { cnic = (CnicEntry.Text ?? "").Trim() });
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
