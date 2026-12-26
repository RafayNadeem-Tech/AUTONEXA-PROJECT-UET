using AutoNexaAndroid.Models;
using AutoNexaAndroid.Services;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Storage;
namespace AutoNexaAndroid.Pages
{
    public partial class DealerApplyPage : ContentPage
    {
        private int applicationId;
        public DealerApplyPage() { InitializeComponent(); Ui.ApplyLanguage(this); }
        protected override async void OnAppearing() { base.OnAppearing(); await Load(); }
        private async Task Load()
        {
            var (_, _, apps) = await ApiClient.Get<List<DealerApplicationDto>>(
                "api/my/dealer-applications");
            if (apps != null && apps.Count > 0)
            {
                applicationId = apps[0].ApplicationId;
                AppStatusLabel.Text = "Latest: " + apps[0].ShopName + " - " + apps[0].Status +
                    "  |  Documents: " + apps[0].DocumentCount;
            }
            else AppStatusLabel.Text = "No dealer application yet.";
        }
        private async void OnSubmitClicked(object sender, EventArgs e)
        {
            if (string.IsNullOrWhiteSpace(ShopEntry.Text))
            { Ui.SetStatus(StatusLabel, "Enter shop name.", StatusKind.Warning); return; }
            var (ok, message, data) = await ApiClient.Post<MessageDto>(
                "api/my/dealer-application", new
                {
                    shopName = ShopEntry.Text.Trim(),
                    address = (AddressEntry.Text ?? "").Trim(),
                    city = (CityEntry.Text ?? "").Trim(),
                    phone = ApiClient.CurrentUser?.PhoneNumber ?? "",
                    documentNote = (DocNoteEntry.Text ?? "").Trim()
                });
            if (ok && data != null) applicationId = data.ApplicationId;
            Ui.SetStatus(StatusLabel, message, ok ? StatusKind.Success : StatusKind.Error);
            if (ok) await Load();
        }
        private async void OnUploadDocClicked(object sender, EventArgs e)
        {
            var file = await FilePicker.Default.PickAsync(new PickOptions
            {
                PickerTitle = "Select dealer document (max 5 MB)",
                FileTypes = new FilePickerFileType(new Dictionary<DevicePlatform, IEnumerable<string>>
                {
                    { DevicePlatform.Android, new[] { "image/jpeg", "image/png", "image/webp", "application/pdf" } }
                })
            });
            if (file == null) return;
            using var stream = await file.OpenReadAsync();
            var (ok, message, _) = await ApiClient.Upload(
                "api/my/dealer-documents/upload",
                new Dictionary<string, string> { ["applicationId"] = applicationId.ToString() },
                new List<(string, string, string, Stream)>
                {
                    ("file", file.FileName, file.ContentType ?? "application/octet-stream", stream)
                });
            Ui.SetStatus(StatusLabel, message, ok ? StatusKind.Success : StatusKind.Error);
            if (ok) await Load();
        }
    }
}
