using System.Collections.ObjectModel;
using AutoNexaAndroid.Models;
using AutoNexaAndroid.Services;
using Microsoft.Maui.Controls;

namespace AutoNexaAndroid.Pages
{
    // Admin support tickets, dealer applications and dealer documents.
    public partial class AdminSupportPage : ContentPage
    {
        private readonly ObservableCollection<TicketDto> tickets=new ObservableCollection<TicketDto>();
        private readonly ObservableCollection<DealerApplicationDto> dealers=new ObservableCollection<DealerApplicationDto>();
        private readonly ObservableCollection<DealerDocumentDto> docs=new ObservableCollection<DealerDocumentDto>();
        private readonly BusyGuard guard=new BusyGuard(); private string mode="Tickets";
        public AdminSupportPage(){InitializeComponent();Ui.ApplyLanguage(this);TicketsList.ItemsSource=tickets;DealersList.ItemsSource=dealers;DocsList.ItemsSource=docs;}
        protected override async void OnAppearing(){base.OnAppearing();await Load();}
        private void Show(string next){mode=next;TicketsList.IsVisible=next=="Tickets";DealersList.IsVisible=next=="Dealers";DocsList.IsVisible=next=="Docs";
            TicketsChip.Style=(Style)Application.Current.Resources[next=="Tickets"?"ChipSelectedButton":"ChipButton"];
            DealersChip.Style=(Style)Application.Current.Resources[next=="Dealers"?"ChipSelectedButton":"ChipButton"];
            DocsChip.Style=(Style)Application.Current.Resources[next=="Docs"?"ChipSelectedButton":"ChipButton"];}
        private async Task Load(){LoadingIndicator.IsRunning=LoadingIndicator.IsVisible=true;
            if(mode=="Tickets"){var(ok,m,d)=await ApiClient.Get<List<TicketDto>>("api/admin/tickets?page=1&pageSize=50");Finish(ok,m);tickets.Clear();if(d!=null)foreach(var x in d)tickets.Add(x);}
            else if(mode=="Dealers"){var(ok,m,d)=await ApiClient.Get<List<DealerApplicationDto>>("api/admin/dealer-applications");Finish(ok,m);dealers.Clear();if(d!=null)foreach(var x in d)dealers.Add(x);}
            else{var(ok,m,d)=await ApiClient.Get<List<DealerDocumentDto>>("api/admin/dealer-documents?page=1&pageSize=50");Finish(ok,m);docs.Clear();if(d!=null)foreach(var x in d)docs.Add(x);}}
        private void Finish(bool ok,string m){LoadingIndicator.IsRunning=LoadingIndicator.IsVisible=false;PullRefresh.IsRefreshing=false;Ui.SetStatus(StatusLabel,ok?"":m,StatusKind.Error);}
        private async void OnTicketsClicked(object s,EventArgs e){Show("Tickets");await Load();}
        private async void OnDealersClicked(object s,EventArgs e){Show("Dealers");await Load();}
        private async void OnDocsClicked(object s,EventArgs e){Show("Docs");await Load();}
        private async void OnPullRefresh(object s,EventArgs e)=>await Load();
        private async void OnTicketSelected(object s,SelectionChangedEventArgs e){if(e.CurrentSelection.FirstOrDefault() is TicketDto t){((CollectionView)s).SelectedItem=null;await Navigation.PushAsync(new AdminTicketPage(t));}}
        private async Task Act(string path,string title,string text){if(!await Ui.Confirm(this,title,text,"Yes","Cancel"))return;if(!guard.TryEnter())return;
            try{var(ok,m,_)=await ApiClient.Post<MessageDto>(path,new{note="Reviewed by Admin"});Ui.SetStatus(StatusLabel,m,ok?StatusKind.Success:StatusKind.Error);if(ok)await Load();}finally{guard.Exit();}}
        private async void OnApproveDealerClicked(object s,EventArgs e){if(((Button)s).BindingContext is DealerApplicationDto d)await Act("api/admin/dealer-applications/"+d.ApplicationId+"/approve","Approve dealer?","Check documents first. User becomes Dealer and must login again.");}
        private async void OnRejectDealerClicked(object s,EventArgs e){if(((Button)s).BindingContext is DealerApplicationDto d)await Act("api/admin/dealer-applications/"+d.ApplicationId+"/reject","Reject dealer?","If user is Dealer, role returns to Buyer.");}
        private async void OnViewDocClicked(object s,EventArgs e){if(((Button)s).BindingContext is DealerDocumentDto d)await Navigation.PushAsync(new ProofViewerPage("Dealer document #"+d.DocumentId,"api/dealer-documents/"+d.DocumentId+"/file",d.FileName));}
    }
}
