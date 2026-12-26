using System.Collections.ObjectModel;
using AutoNexaAndroid.Models;
using AutoNexaAndroid.Services;
using Microsoft.Maui.Controls;

namespace AutoNexaAndroid.Pages
{
    // Admin catalogue: cars (including hidden), deals, dealer quotes.
    public partial class AdminCarsDealsPage : ContentPage
    {
        private readonly ObservableCollection<CarDto> cars = new ObservableCollection<CarDto>();
        private readonly ObservableCollection<DealDto> deals = new ObservableCollection<DealDto>();
        private readonly ObservableCollection<QuoteDto> quotes = new ObservableCollection<QuoteDto>();
        private readonly BusyGuard guard = new BusyGuard();
        private string mode = "Cars";
        public AdminCarsDealsPage() { InitializeComponent(); Ui.ApplyLanguage(this);
            CarsList.ItemsSource=cars; DealsList.ItemsSource=deals; QuotesList.ItemsSource=quotes;
            DealDeadlinePicker.Date = DateTime.Today.AddDays(14); DealDeadlinePicker.MinimumDate = DateTime.Today.AddDays(1); }
        protected override async void OnAppearing(){ base.OnAppearing(); await Load(); }
        private void Show(string next){ mode=next; CarsList.IsVisible=next=="Cars"; DealsList.IsVisible=next=="Deals"; QuotesList.IsVisible=next=="Quotes";
            CarsChip.Style=(Style)Application.Current.Resources[next=="Cars"?"ChipSelectedButton":"ChipButton"];
            DealsChip.Style=(Style)Application.Current.Resources[next=="Deals"?"ChipSelectedButton":"ChipButton"];
            QuotesChip.Style=(Style)Application.Current.Resources[next=="Quotes"?"ChipSelectedButton":"ChipButton"]; }
        private async Task Load(){ LoadingIndicator.IsRunning=LoadingIndicator.IsVisible=true;
            if(mode=="Cars"){ var(ok,m,d)=await ApiClient.Get<List<CarDto>>("api/admin/cars?page=1&pageSize=50"); Finish(ok,m); cars.Clear(); if(d!=null) foreach(var x in d) cars.Add(x); }
            else if(mode=="Deals"){ var(ok,m,d)=await ApiClient.Get<List<DealDto>>("api/deals?page=1&pageSize=50"); Finish(ok,m); deals.Clear(); if(d!=null) foreach(var x in d) deals.Add(x); }
            else { var(ok,m,d)=await ApiClient.Get<List<QuoteDto>>("api/quotes"); Finish(ok,m); quotes.Clear(); if(d!=null) foreach(var x in d) quotes.Add(x); } }
        private void Finish(bool ok,string m){ LoadingIndicator.IsRunning=LoadingIndicator.IsVisible=false; PullRefresh.IsRefreshing=false; Ui.SetStatus(StatusLabel,ok?"":m,StatusKind.Error); }
        private async void OnCarsClicked(object s,EventArgs e){Show("Cars"); await Load();}
        private async void OnDealsClicked(object s,EventArgs e){Show("Deals"); await Load();}
        private async void OnQuotesClicked(object s,EventArgs e){Show("Quotes"); await Load();}
        private async void OnPullRefresh(object s,EventArgs e)=>await Load();
        private async void OnAddCarClicked(object s,EventArgs e)=>await Navigation.PushAsync(new AdminCarEditPage(null));
        private void OnToggleDealClicked(object s,EventArgs e)=>DealForm.IsVisible=!DealForm.IsVisible;
        private void OnDealForCarClicked(object s,EventArgs e){ if(((Button)s).BindingContext is CarDto c){ DealVehicleEntry.Text=c.VehicleId.ToString(); DealForm.IsVisible=true; Ui.SetStatus(StatusLabel,"Deal form filled for "+c.Title+" (Car ID "+c.VehicleId+").",StatusKind.Success);} }
        private async void OnCreateDealClicked(object s,EventArgs e){
            if(!int.TryParse(DealVehicleEntry.Text,out int vehicleId)||!int.TryParse(DealTargetEntry.Text,out int target)||!decimal.TryParse(DealDiscountEntry.Text,out decimal discount))
            { Ui.SetStatus(StatusLabel,"Enter Car ID, target size and discount percent.",StatusKind.Warning); return; }
            if(!guard.TryEnter()) return;
            try{ var(ok,m,_)=await ApiClient.Post<MessageDto>("api/admin/deals",new{vehicleId,targetGroupSize=target,deadlineDate=$"{DealDeadlinePicker.Date:yyyy-MM-dd}",discountPercent=discount});
                Ui.SetStatus(StatusLabel,m,ok?StatusKind.Success:StatusKind.Error); if(ok){DealForm.IsVisible=false; Show("Deals"); await Load();} } finally{guard.Exit();} }
        private async void OnEditCarClicked(object s,EventArgs e){ if(((Button)s).BindingContext is CarDto c) await Navigation.PushAsync(new AdminCarEditPage(c)); }
        private async Task Act(string path,string title,string text){ if(!await Ui.Confirm(this,title,text,"Yes","Cancel")) return; if(!guard.TryEnter()) return;
            try{ var(ok,m,_)=await ApiClient.Post<MessageDto>(path,new{}); Ui.SetStatus(StatusLabel,m,ok?StatusKind.Success:StatusKind.Error); if(ok) await Load(); } finally{guard.Exit();} }
        private async void OnToggleCarClicked(object s,EventArgs e){ if(((Button)s).BindingContext is CarDto c) await Act("api/admin/cars/"+c.VehicleId+(c.IsAvailable?"/deactivate":"/activate"),c.IsAvailable?"Hide car?":"Show car?",c.Title); }
        private async void OnApproveCarClicked(object s,EventArgs e){ if(((Button)s).BindingContext is CarDto c) await Act("api/admin/cars/"+c.VehicleId+"/approve","Approve car?","Car becomes visible to buyers: "+c.Title); }
        private async void OnRejectCarClicked(object s,EventArgs e){ if(((Button)s).BindingContext is CarDto c) await Act("api/admin/cars/"+c.VehicleId+"/reject","Reject car?","Car stays hidden. Dealer can edit and submit again."); }
        private async void OnOpenDealClicked(object s,EventArgs e){ if(((Button)s).BindingContext is DealDto d) await Navigation.PushAsync(new DealDetailPage(d)); }
        private async void OnCloseDealClicked(object s,EventArgs e){ if(((Button)s).BindingContext is DealDto d) await Act("api/admin/deals/"+d.DealId+"/close","Close deal?","No new buyers can join after closing."); }
        private async void OnCancelDealClicked(object s,EventArgs e){ if(((Button)s).BindingContext is DealDto d) await Act("api/admin/deals/"+d.DealId+"/cancel","Cancel deal?","Pending tokens cancel. Held tokens get refund requests."); }
        private async void OnAcceptQuoteClicked(object s,EventArgs e){
            if(((Button)s).BindingContext is not QuoteDto q) return;
            if(!await Ui.Confirm(this,"Accept quote?","This locks the group price with "+q.DealerName+".","Yes","Cancel")) return;
            if(!guard.TryEnter()) return;
            try{
                var(ok,m,_)=await ApiClient.Post<MessageDto>("api/admin/quotes/"+q.QuoteId+"/accept",new{note=""});
                if(!ok && m.Contains("not full")){
                    string reason=await DisplayPromptAsync("Group not full",
                        "Locking now closes joining. Type the override reason (saved in audit log):",
                        "Accept with reason","Cancel");
                    if(string.IsNullOrWhiteSpace(reason)){ Ui.SetStatus(StatusLabel,"Quote not accepted. Group is not full.",StatusKind.Warning); return; }
                    (ok,m,_)=await ApiClient.Post<MessageDto>("api/admin/quotes/"+q.QuoteId+"/accept",new{note=reason.Trim()});
                }
                Ui.SetStatus(StatusLabel,m,ok?StatusKind.Success:StatusKind.Error);
                if(ok) await Load();
            } finally{guard.Exit();}
        }
    }
}
