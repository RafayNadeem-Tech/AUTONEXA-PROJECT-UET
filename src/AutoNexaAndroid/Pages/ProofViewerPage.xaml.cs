using AutoNexaAndroid.Services;
using Microsoft.Maui.ApplicationModel;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Storage;

namespace AutoNexaAndroid.Pages
{
    // Admin/owner proof + dealer document viewer. Downloads with login
    // token, shows image in app, PDF opens through system share/open.
    public partial class ProofViewerPage : ContentPage
    {
        private readonly string path;
        private readonly string fileName;
        private byte[] bytes;
        private string contentType = "";
        private string localPath;

        public ProofViewerPage(string title, string path, string fileName)
        {
            InitializeComponent(); Ui.ApplyLanguage(this);
            TitleLabel.Text = title;
            this.path = path;
            this.fileName = string.IsNullOrWhiteSpace(fileName) ? "autonexa-file" : fileName;
        }

        protected override async void OnAppearing()
        {
            base.OnAppearing();
            SetSecureFlag(true); // no screenshots of proofs/bank documents

            if (bytes != null) return;
            LoadingIndicator.IsRunning = LoadingIndicator.IsVisible = true;
            var (ok, message, data, type) = await ApiClient.Download(path);
            LoadingIndicator.IsRunning = LoadingIndicator.IsVisible = false;
            if (!ok)
            {
                Ui.SetStatus(StatusLabel, message, StatusKind.Error);
                return;
            }
            bytes = data; contentType = type;
            if (type.StartsWith("image/"))
            {
                ProofImage.Source = ImageSource.FromStream(() => new MemoryStream(bytes));
                ProofImage.IsVisible = true;
            }
            else PdfLabel.IsVisible = true;
        }

        private async void OnOpenClicked(object sender, EventArgs e)
        {
            if (bytes == null)
            {
                Ui.SetStatus(StatusLabel, "File not loaded yet.", StatusKind.Warning);
                return;
            }
            // Random cache name (never the original file name), deleted
            // when leaving this page (M9).
            string ext = Path.GetExtension(fileName);
            if (string.IsNullOrWhiteSpace(ext) || ext.Length > 6) ext = ".pdf";
            localPath = Path.Combine(FileSystem.CacheDirectory,
                "autonexa-proof-" + Guid.NewGuid().ToString("N") + ext);
            await File.WriteAllBytesAsync(localPath, bytes);
            await Launcher.Default.OpenAsync(new OpenFileRequest
            {
                Title = TitleLabel.Text,
                File = new ReadOnlyFile(localPath, contentType)
            });
        }

        protected override void OnDisappearing()
        {
            base.OnDisappearing();
            SetSecureFlag(false);
            try { if (localPath != null && File.Exists(localPath)) File.Delete(localPath); }
            catch { }
            localPath = null;
        }

        private static void SetSecureFlag(bool secure)
        {
#if ANDROID
            var window = Microsoft.Maui.ApplicationModel.Platform.CurrentActivity?.Window;
            if (window == null) return;
            if (secure)
                window.SetFlags(Android.Views.WindowManagerFlags.Secure,
                    Android.Views.WindowManagerFlags.Secure);
            else
                window.ClearFlags(Android.Views.WindowManagerFlags.Secure);
#endif
        }
    }
}
