using System.Collections.ObjectModel;
using AutoNexaAndroid.Models;
using AutoNexaAndroid.Services;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Storage;

namespace AutoNexaAndroid.Pages
{
    // Admin OR Dealer add/edit car + gallery pictures. Save car first,
    // then upload. Dealer cars stay hidden/Pending until Admin approves.
    public partial class AdminCarEditPage : ContentPage
    {
        private CarDto car;
        private readonly bool dealerMode;
        private string CarsPath => dealerMode ? "api/dealer/cars" : "api/admin/cars";
        private string ImagesPath => dealerMode ? "api/dealer/cars/images/" : "api/admin/cars/images/";
        private readonly ObservableCollection<CarImageDto> pictures = new ObservableCollection<CarImageDto>();
        private readonly BusyGuard guard = new BusyGuard();
        public AdminCarEditPage(CarDto existing, bool dealerMode = false)
        { InitializeComponent(); Ui.ApplyLanguage(this); car = existing;
          this.dealerMode = dealerMode; PicturesList.ItemsSource = pictures;
          if (dealerMode) SubtitleLabel.Text =
            "Add your car details and pictures. Car stays hidden until Admin approves it.";
          TypePicker.SelectedIndex = 1; // Used by default
          TransmissionPicker.SelectedIndex = 0; FuelPicker.SelectedIndex = 0;
          PriceDatePicker.Date = DateTime.Today;
          if (car != null) Fill(); else HeadingLabel.Text = "Add Car"; }
        private void Fill(){ HeadingLabel.Text=(dealerMode?"My Car #":"Edit Car #")+car.VehicleId; PicturesPanel.IsVisible=true;
            MakeEntry.Text=car.Make; ModelEntry.Text=car.Model; VariantEntry.Text=car.Variant; YearEntry.Text=car.Year.ToString();
            PriceEntry.Text=car.BasePrice.ToString("0"); ColourEntry.Text=car.Colour; CityEntry.Text=car.City;
            TypePicker.SelectedItem=car.VehicleType=="Used"?"Used":"New"; TransmissionPicker.SelectedItem=car.Transmission=="Manual"?"Manual":"Automatic";
            CcEntry.Text=car.EngineCapacityCc.ToString(); FuelPicker.SelectedItem=string.IsNullOrWhiteSpace(car.FuelType)?"Petrol":car.FuelType;
            SeatsEntry.Text=car.Seats.ToString(); DiscountEntry.Text=car.GroupDiscountPercent.ToString("0.##");
            DeliveryEntry.Text=car.EstimatedDeliveryDays.ToString(); MileageEntry.Text=car.MileageKm.ToString();
            ConditionEntry.Text=car.Condition; PriceSourceEntry.Text=car.PriceSource;
            if(DateTime.TryParse(car.PriceDate,out var d)) PriceDatePicker.Date=d;
            FeaturesEditor.Text=car.Features; ConditionNotesEditor.Text=car.ConditionNotes; }
        protected override async void OnAppearing(){ base.OnAppearing(); if(car!=null) await LoadPictures(); }
        private async Task LoadPictures(){ var(ok,m,d)=await ApiClient.Get<List<CarImageDto>>("api/cars/"+car.VehicleId+"/images");
            pictures.Clear(); if(d!=null) foreach(var x in d) pictures.Add(x);
            PicturesList.HeightRequest = Math.Max(120, Math.Min(900, pictures.Count*280));
            if(!ok) Ui.SetStatus(StatusLabel,m,StatusKind.Error); }
        private static decimal Money(string s)=>decimal.TryParse((s??"").Replace(",","").Replace("PKR","").Trim(),out var v)?v:0;
        private static int Num(string s,int fallback=0)=>int.TryParse((s??"").Replace(",","").Trim(),out var v)?v:fallback;
        private async void OnSaveClicked(object sender,EventArgs e){
            if(string.IsNullOrWhiteSpace(MakeEntry.Text)||string.IsNullOrWhiteSpace(ModelEntry.Text)||Money(PriceEntry.Text)<=0)
            { Ui.SetStatus(StatusLabel,"Enter make, model and market price.",StatusKind.Warning); return; }
            if(!guard.TryEnter()) return; SaveButton.IsEnabled=false;
            try{ var body=new{make=MakeEntry.Text.Trim(),model=ModelEntry.Text.Trim(),variant=VariantEntry.Text?.Trim()??"",
                    year=Num(YearEntry.Text,DateTime.Today.Year),basePrice=Money(PriceEntry.Text),colour=ColourEntry.Text?.Trim()??"",
                    vehicleType=TypePicker.SelectedItem?.ToString()??"Used",transmission=TransmissionPicker.SelectedItem?.ToString()??"Automatic",
                    engineCapacityCc=Num(CcEntry.Text),fuelType=FuelPicker.SelectedItem?.ToString()??"Petrol",seats=Num(SeatsEntry.Text,5),
                    groupDiscountPercent=Money(DiscountEntry.Text),estimatedDeliveryDays=Num(DeliveryEntry.Text,60),mileageKm=Num(MileageEntry.Text),
                    condition=ConditionEntry.Text?.Trim()??"",city=CityEntry.Text?.Trim()??"",priceSource=PriceSourceEntry.Text?.Trim()??"",
                    priceDate=$"{PriceDatePicker.Date:yyyy-MM-dd}",features=FeaturesEditor.Text?.Trim()??"",conditionNotes=ConditionNotesEditor.Text?.Trim()??""};
                var(ok,m,d)=car==null?await ApiClient.Post<MessageDto>(CarsPath,body):await ApiClient.Put<MessageDto>(CarsPath+"/"+car.VehicleId,body);
                Ui.SetStatus(StatusLabel,m,ok?StatusKind.Success:StatusKind.Error);
                if(ok&&car==null&&d!=null&&d.CarId>0){ var(gok,_,fresh)=await ApiClient.Get<CarDto>(CarsPath+"/"+d.CarId); if(gok&&fresh!=null){car=fresh; Fill(); await LoadPictures();} else PicturesPanel.IsVisible=true; }
            } finally{ SaveButton.IsEnabled=true; guard.Exit(); } }
        private async void OnUploadPicturesClicked(object sender,EventArgs e){
            if(car==null){ Ui.SetStatus(StatusLabel,"Save car first, then upload pictures.",StatusKind.Warning); return; }
            var picked=await FilePicker.Default.PickMultipleAsync(new PickOptions{PickerTitle="Choose car pictures",
                FileTypes=new FilePickerFileType(new Dictionary<DevicePlatform,IEnumerable<string>>{{DevicePlatform.Android,new[]{"image/jpeg","image/png","image/webp"}}})});
            var files=new List<FileResult>(picked??Enumerable.Empty<FileResult>()); if(files.Count==0) return;
            if(!guard.TryEnter()) return; var streams=new List<Stream>();
            try{ var upload=new List<(string,string,string,Stream)>();
                foreach(var f in files.Take(10)){ var stream=await f.OpenReadAsync(); streams.Add(stream); upload.Add(("files",f.FileName,f.ContentType??"image/jpeg",stream)); }
                var(ok,m,_)=await ApiClient.Upload(CarsPath+"/"+car.VehicleId+"/images",new Dictionary<string,string>(),upload);
                Ui.SetStatus(StatusLabel,m,ok?StatusKind.Success:StatusKind.Error); if(ok) await LoadPictures();
            } finally{ foreach(var s in streams) s.Dispose(); guard.Exit(); } }
        private async void OnMakeMainClicked(object sender,EventArgs e){ if(((Button)sender).BindingContext is not CarImageDto img||!guard.TryEnter()) return;
            try{ var(ok,m,_)=await ApiClient.Post<MessageDto>(ImagesPath+img.ImageId+"/main",new{}); Ui.SetStatus(StatusLabel,m,ok?StatusKind.Success:StatusKind.Error); if(ok) await LoadPictures(); } finally{guard.Exit();} }
        private async void OnDeletePictureClicked(object sender,EventArgs e){ if(((Button)sender).BindingContext is not CarImageDto img) return;
            if(!await Ui.Confirm(this,"Delete picture?","This picture will be removed from the car gallery.","Delete","Cancel")) return; if(!guard.TryEnter()) return;
            try{ var(ok,m,_)=await ApiClient.Delete<MessageDto>(ImagesPath+img.ImageId); Ui.SetStatus(StatusLabel,m,ok?StatusKind.Success:StatusKind.Error); if(ok) await LoadPictures(); } finally{guard.Exit();} }
    }
}
