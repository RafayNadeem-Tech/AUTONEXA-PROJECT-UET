using AutoNexaAndroid.Models;
using AutoNexaAndroid.Services;
using Microsoft.Maui.Controls;

namespace AutoNexaAndroid.Pages
{
    // Admin ticket reply with Answered/Open/Closed status.
    public partial class AdminTicketPage : ContentPage
    {
        private readonly TicketDto ticket; private readonly BusyGuard guard=new BusyGuard();
        public AdminTicketPage(TicketDto ticket){InitializeComponent();Ui.ApplyLanguage(this);this.ticket=ticket;
            TitleLabel.Text=ticket.TitleText;StatusTextLabel.Text=ticket.StatusText;StatusTextLabel.TextColor=ticket.StatusColor;ThemeService.RegisterWeak(this,()=>StatusTextLabel.TextColor=ticket.StatusColor);
            MessageLabel.Text=ticket.Message;RepliesLabel.Text=ticket.RepliesText;StatusPicker.SelectedIndex=0;}
        private async void OnSendClicked(object sender,EventArgs e){
            if(string.IsNullOrWhiteSpace(ReplyEditor.Text)){Ui.SetStatus(StatusLabel,"Type a reply first.",StatusKind.Warning);return;}
            if(!guard.TryEnter())return;
            try{var(ok,m,_)=await ApiClient.Post<MessageDto>("api/tickets/"+ticket.TicketId+"/reply",new{message=ReplyEditor.Text.Trim(),status=StatusPicker.SelectedItem?.ToString()??"Answered"});
                Ui.SetStatus(StatusLabel,m,ok?StatusKind.Success:StatusKind.Error);if(ok)await Navigation.PopAsync();}finally{guard.Exit();}}
    }
}
