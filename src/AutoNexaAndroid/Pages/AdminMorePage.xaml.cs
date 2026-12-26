using System.Collections.ObjectModel;
using AutoNexaAndroid.Models;
using AutoNexaAndroid.Services;
using Microsoft.Maui.Controls;

namespace AutoNexaAndroid.Pages
{
    // Admin bookings/delivery, inspection entry, reminders, audit.
    public partial class AdminMorePage : ContentPage
    {
        private readonly ObservableCollection<BookingDto> bookings=new ObservableCollection<BookingDto>();
        private readonly ObservableCollection<AuditDto> audit=new ObservableCollection<AuditDto>();
        private readonly BusyGuard guard=new BusyGuard(); private string mode="Bookings";
        private int page=1; private bool hasMore=true; private bool loading;
        public AdminMorePage(){InitializeComponent();Ui.ApplyLanguage(this);BookingsList.ItemsSource=bookings;AuditList.ItemsSource=audit;ResultPicker.SelectedIndex=0;}
        protected override async void OnAppearing(){base.OnAppearing();if(bookings.Count==0)await Load(true);}
        private void Show(string next){mode=next;BookingsList.IsVisible=next=="Bookings";AuditList.IsVisible=next=="Audit";
            BookingsChip.Style=(Style)Application.Current.Resources[next=="Bookings"?"ChipSelectedButton":"ChipButton"];
            AuditChip.Style=(Style)Application.Current.Resources[next=="Audit"?"ChipSelectedButton":"ChipButton"];}
        private async Task Load(bool reset){if(loading)return;loading=true;LoadingIndicator.IsRunning=LoadingIndicator.IsVisible=true;
            if(mode=="Bookings"){if(reset){page=1;hasMore=true;bookings.Clear();}
                var(ok,m,d)=await ApiClient.Get<List<BookingDto>>("api/admin/bookings?page="+page+"&pageSize=50");Finish(ok,m);
                if(d!=null)foreach(var x in d)bookings.Add(x);hasMore=d!=null&&d.Count==50;if(hasMore)page++;}
            else{var(ok,m,d)=await ApiClient.Get<List<AuditDto>>("api/admin/audit-log?page=1&pageSize=50");Finish(ok,m);audit.Clear();if(d!=null)foreach(var x in d)audit.Add(x);}
            loading=false;}
        private void Finish(bool ok,string m){LoadingIndicator.IsRunning=LoadingIndicator.IsVisible=false;PullRefresh.IsRefreshing=false;Ui.SetStatus(StatusLabel,ok?"":m,StatusKind.Error);}
        private async void OnBookingsClicked(object s,EventArgs e){Show("Bookings");await Load(true);}
        private async void OnAuditClicked(object s,EventArgs e){Show("Audit");await Load(true);}
        private async void OnPullRefresh(object s,EventArgs e)=>await Load(true);
        private async void OnLoadMoreBookings(object s,EventArgs e){if(mode=="Bookings"&&hasMore)await Load(false);}
        private async void OnStageClicked(object s,EventArgs e){if(((Button)s).BindingContext is not BookingDto b)return;
            string stage=await DisplayActionSheetAsync("Delivery stage for booking #"+b.BookingId,"Cancel",null,"Booked","PayOrder","Allocated","Ready","Delivered");
            if(string.IsNullOrWhiteSpace(stage)||stage=="Cancel"||!guard.TryEnter())return;
            try{var(ok,m,_)=await ApiClient.Post<MessageDto>("api/admin/bookings/"+b.BookingId+"/delivery-stage",new{stage});
                Ui.SetStatus(StatusLabel,m,ok?StatusKind.Success:StatusKind.Error);if(ok)await Load(true);}finally{guard.Exit();}}
        private async void OnRemindersClicked(object s,EventArgs e){if(!await Ui.Confirm(this,"Run reminders?","Closing-soon and expired-deal checks will run now. Expired deals cancel with refund requests.","Run","Cancel"))return;if(!guard.TryEnter())return;
            try{var(ok,m,_)=await ApiClient.Post<MessageDto>("api/admin/reminders/run",new{});Ui.SetStatus(StatusLabel,m,ok?StatusKind.Success:StatusKind.Error);}finally{guard.Exit();}}
        private void OnToggleInspectionClicked(object s,EventArgs e)=>InspectionForm.IsVisible=!InspectionForm.IsVisible;
        private async void OnSaveInspectionClicked(object s,EventArgs e){
            if(!int.TryParse(InspectionCarEntry.Text,out int carId)||string.IsNullOrWhiteSpace(InspectorEntry.Text)||!int.TryParse(PassedEntry.Text,out int passed)||!int.TryParse(TotalEntry.Text,out int total))
            {Ui.SetStatus(StatusLabel,"Enter Car ID, inspector, passed and total points.",StatusKind.Warning);return;}
            if(!guard.TryEnter())return;
            try{var(ok,m,_)=await ApiClient.Post<MessageDto>("api/admin/cars/"+carId+"/inspection",new{inspectorName=InspectorEntry.Text.Trim(),checkpointsPassed=passed,totalCheckpoints=total,result=ResultPicker.SelectedItem?.ToString()??"Conditional",reportNotes=InspectionNotesEditor.Text?.Trim()??"",checklist=ChecklistEditor.Text?.Trim()??""});
                Ui.SetStatus(StatusLabel,m,ok?StatusKind.Success:StatusKind.Error);if(ok)InspectionForm.IsVisible=false;}finally{guard.Exit();}}
    }
}
