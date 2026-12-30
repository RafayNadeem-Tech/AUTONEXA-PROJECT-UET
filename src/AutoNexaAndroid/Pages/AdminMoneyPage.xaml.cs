using System.Collections.ObjectModel;
using AutoNexaAndroid.Models;
using AutoNexaAndroid.Services;
using Microsoft.Maui.Controls;

namespace AutoNexaAndroid.Pages
{
    // Admin joins + money queues. One visible list at a time.
    // Joins: confirm TokenPending joins directly (no proof upload).
    public partial class AdminMoneyPage : ContentPage
    {
        private readonly ObservableCollection<BookingDto> joins = new ObservableCollection<BookingDto>();
        private readonly ObservableCollection<RefundDto> refunds = new ObservableCollection<RefundDto>();
        private readonly ObservableCollection<PaymentDto> payments = new ObservableCollection<PaymentDto>();
        private readonly ObservableCollection<CancellationDto> cancels = new ObservableCollection<CancellationDto>();
        private readonly BusyGuard guard = new BusyGuard();
        private string mode = "Joins";
        public AdminMoneyPage() { InitializeComponent(); Ui.ApplyLanguage(this);
            JoinsList.ItemsSource = joins; RefundsList.ItemsSource = refunds; PaymentsList.ItemsSource = payments; CancelsList.ItemsSource = cancels; }
        protected override async void OnAppearing() { base.OnAppearing(); await Load(); }
        private void Show(string next)
        { mode = next; JoinsList.IsVisible = next == "Joins"; RefundsList.IsVisible = next == "Refunds"; PaymentsList.IsVisible = next == "Payments"; CancelsList.IsVisible = next == "Cancels";
          JoinsChip.Style = (Style)Application.Current.Resources[next == "Joins" ? "ChipSelectedButton" : "ChipButton"];
          RefundsChip.Style = (Style)Application.Current.Resources[next == "Refunds" ? "ChipSelectedButton" : "ChipButton"];
          PaymentsChip.Style = (Style)Application.Current.Resources[next == "Payments" ? "ChipSelectedButton" : "ChipButton"];
          CancelsChip.Style = (Style)Application.Current.Resources[next == "Cancels" ? "ChipSelectedButton" : "ChipButton"]; }
        private async Task Load()
        { LoadingIndicator.IsRunning = LoadingIndicator.IsVisible = true;
          if (mode == "Joins") { var (ok,m,d)=await ApiClient.Get<List<BookingDto>>("api/admin/bookings?page=1&pageSize=50&status=TokenPending"); Finish(ok,m); joins.Clear(); if(d!=null) foreach(var x in d) joins.Add(x); }
          else if (mode == "Refunds") { var (ok,m,d)=await ApiClient.Get<List<RefundDto>>("api/admin/refunds?page=1&pageSize=50"); Finish(ok,m); refunds.Clear(); if(d!=null) foreach(var x in d) refunds.Add(x); }
          else if (mode == "Cancels") { var (ok,m,d)=await ApiClient.Get<List<CancellationDto>>("api/admin/cancellation-requests?page=1&pageSize=50"); Finish(ok,m); cancels.Clear(); if(d!=null) foreach(var x in d) cancels.Add(x); }
          else { var (ok,m,d)=await ApiClient.Get<List<PaymentDto>>("api/admin/pending-payments?page=1&pageSize=50"); Finish(ok,m); payments.Clear(); if(d!=null) foreach(var x in d) payments.Add(x); } }
        private void Finish(bool ok,string m){ LoadingIndicator.IsRunning=LoadingIndicator.IsVisible=false; PullRefresh.IsRefreshing=false; Ui.SetStatus(StatusLabel, ok?"":m, StatusKind.Error); }
        private async void OnJoinsClicked(object s,EventArgs e){ Show("Joins"); await Load(); }
        private async void OnRefundsClicked(object s,EventArgs e){ Show("Refunds"); await Load(); }
        private async void OnPaymentsClicked(object s,EventArgs e){ Show("Payments"); await Load(); }
        private async void OnCancelsClicked(object s,EventArgs e){ Show("Cancels"); await Load(); }
        private async void OnPullRefresh(object s,EventArgs e)=>await Load();
        private async Task Act(string path, object body, string title, string text)
        { if(!await Ui.Confirm(this,title,text,"Yes","Cancel")) return; if(!guard.TryEnter()) return;
          try{ var(ok,m,_)=await ApiClient.Post<MessageDto>(path,body); Ui.SetStatus(StatusLabel,m,ok?StatusKind.Success:StatusKind.Error); if(ok) await Load(); } finally{guard.Exit();} }
        private async void OnConfirmJoinClicked(object s,EventArgs e){ if(((Button)s).BindingContext is BookingDto b) await Act("api/admin/bookings/"+b.BookingId+"/confirm-join",new{},"Confirm join?","Confirm "+b.BuyerName+" join for "+b.CarName+"? Token stays pending. No money is marked paid."); }
        private async void OnCancelBookingClicked(object s,EventArgs e){ if(((Button)s).BindingContext is BookingDto b) await Act("api/admin/bookings/"+b.BookingId+"/cancel",new{},"Cancel booking?","Cancel "+b.BuyerName+" booking for "+b.CarName+"?"); }
        private async void OnRefundAccountClicked(object s,EventArgs e){ if(((Button)s).BindingContext is not RefundDto r) return;
            var(ok,m,d)=await ApiClient.Get<RefundAccountDto>("api/admin/refunds/"+r.RefundId+"/account");
            if(ok&&d!=null) await Ui.Alert(this,"Refund bank account",d.DetailText); else Ui.SetStatus(StatusLabel,m,StatusKind.Error); }
        private async void OnApproveRefundClicked(object s,EventArgs e){ if(((Button)s).BindingContext is RefundDto r) await Act("api/admin/refunds/"+r.RefundId+"/process",new{note="Approved"},"Approve refund?","Next step after approval is bank transfer, then Mark Paid."); }
        private async void OnPaidRefundClicked(object s,EventArgs e){ if(((Button)s).BindingContext is RefundDto r) await Act("api/admin/refunds/"+r.RefundId+"/process",new{note="Paid"},"Mark refund paid?","Only after bank transfer is really done."); }
        private async void OnApproveCancelClicked(object s,EventArgs e){ if(((Button)s).BindingContext is CancellationDto r) await Act("api/admin/cancellation-requests/"+r.RequestId+"/review",new{note="Approved",reason=""},"Approve cancellation?","Booking will cancel. Held token goes to refund flow. Completed pay-order follows dealer terms."); }
        private async void OnRejectCancelClicked(object s,EventArgs e){ if(((Button)s).BindingContext is CancellationDto r) await Act("api/admin/cancellation-requests/"+r.RequestId+"/review",new{note="Rejected",reason=""},"Reject cancellation?","Booking stays active."); }
        private async void OnRejectRefundClicked(object s,EventArgs e){ if(((Button)s).BindingContext is RefundDto r) await Act("api/admin/refunds/"+r.RefundId+"/process",new{note="Rejected"},"Reject refund?","Token returns to Held if backend allows this state."); }
    }
}
