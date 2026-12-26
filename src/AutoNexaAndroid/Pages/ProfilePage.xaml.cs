using AutoNexaAndroid.Models;
using AutoNexaAndroid.Services;
using Microsoft.Maui.ApplicationModel.DataTransfer;
using Microsoft.Maui.Controls;

namespace AutoNexaAndroid.Pages
{
    // Profile hub: sections open as sub-pages. Admin/Dealer here, so the
    // 5 bottom tabs stay stable and Bookings never disappears.
    public partial class ProfilePage : ContentPage
    {
        public ProfilePage() { InitializeComponent(); Ui.ApplyLanguage(this); }
        protected override async void OnAppearing() { base.OnAppearing(); await Load(); }

        private async Task Load()
        {
            LoadingIndicator.IsRunning = LoadingIndicator.IsVisible = true;
            var userTask = ApiClient.Get<UserDto>("api/auth/me");
            var referralTask = ApiClient.Get<ReferralDto>("api/my/referral");
            await Task.WhenAll(userTask, referralTask);
            LoadingIndicator.IsRunning = LoadingIndicator.IsVisible = false;
            PullRefresh.IsRefreshing = false;
            var (ok, message, user) = userTask.Result;
            if (!ok || user == null)
            {
                Ui.SetStatus(StatusLabel, message, StatusKind.Error);
                return;
            }
            ApiClient.CurrentUser = user;
            NameLabel.Text = user.FullName;
            RoleLabel.Text = user.Role + (user.Role == "Admin" ? " (only Admin)" : "");
            EmailLabel.Text = user.Email + "  |  " + user.PhoneNumber;
            IdentityLabel.Text = user.IdentityText + "  |  " + user.StatusText;
            AdminButton.IsVisible = user.Role == "Admin";
            DealerButton.IsVisible = user.Role == "Dealer";
            PushLabel.Text = PushService.StatusText;
            var (_, _, referral) = referralTask.Result;
            ReferralLabel.Text = referral == null ? ""
                : "Your code: " + referral.ReferralCode +
                  "  |  Referred users: " + referral.ReferredUsers +
                  "\n" + referral.BenefitStatus;
        }

        private async void OnPullRefresh(object sender, EventArgs e) => await Load();
        private async void OnAdminClicked(object sender, EventArgs e)
            => await Navigation.PushAsync(new AdminPage());
        private async void OnDealerClicked(object sender, EventArgs e)
            => await Navigation.PushAsync(new DealerPage());
        private async void OnIdentityClicked(object sender, EventArgs e)
            => await Navigation.PushAsync(new IdentityPage());
        private async void OnDealerApplyClicked(object sender, EventArgs e)
            => await Navigation.PushAsync(new DealerApplyPage());
        private async void OnWishlistClicked(object sender, EventArgs e)
            => await Navigation.PushAsync(new WishlistPage());
        private async void OnCompareClicked(object sender, EventArgs e)
            => await Navigation.PushAsync(new ComparePage());
        private async void OnCalculatorClicked(object sender, EventArgs e)
            => await Navigation.PushAsync(new CalculatorPage());
        private async void OnSupportClicked(object sender, EventArgs e)
            => await Navigation.PushAsync(new SupportPage());
        private async void OnAppearanceClicked(object sender, EventArgs e)
            => await Navigation.PushAsync(new AppearancePage());
        private async void OnSecurityClicked(object sender, EventArgs e)
            => await Navigation.PushAsync(new SecurityPage());
        private async void OnTermsClicked(object sender, EventArgs e)
            => await Navigation.PushAsync(new TermsPage());
        private async void OnShareInviteClicked(object sender, EventArgs e)
        {
            var (_, _, referral) = await ApiClient.Get<ReferralDto>("api/my/referral");
            if (referral == null)
            {
                Ui.SetStatus(StatusLabel, "Referral code not available.", StatusKind.Warning);
                return;
            }
            await Share.Default.RequestAsync(new ShareTextRequest
            {
                Title = "Invite to AutoNexa", Text = referral.InviteText
            });
        }
        private async void OnLogoutClicked(object sender, EventArgs e)
        {
            await ApiClient.Post<MessageDto>("api/auth/logout", new { });
            await SessionStore.Clear();
            App.GoToLogin();
        }
    }
}
