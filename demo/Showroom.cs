using AutoNexaBackend.Data;
using AutoNexaBackend.Services;
using MySqlConnector;

static class Showroom
{
    public static void Seed(string connection, string folder)
    {
        var db = new DatabaseHelper(connection);
        using var c = new MySqlConnection(connection);
        c.Open();
        int Count(string sql) => Convert.ToInt32(new MySqlCommand(sql,c).ExecuteScalar());
        if (Count("SELECT COUNT(*) FROM Vehicles WHERE Make='Suzuki' AND Model='Swift'")==0)
            db.InsertCar("Suzuki","Swift",2022,3650000,"Red","Used","GLX CVT","Automatic",
                1197,2.5m,14,38000,"Good (TEST sample)","Inspection needed","Petrol",5,"Lahore","Demo TEST sample used-car asking price");
        var catalog = new (string Model,string Image,string City,string Features,int Target)[] {
            ("Alto","alto","Lahore","Compact hatchback, air conditioning, power steering",5),
            ("Cultus","cultus","Islamabad","Split rear seats, alloy wheels, power windows",6),
            ("Wagon R","wagon","Faisalabad","Tall cabin, rear headrests, central locking",8),
            ("City","city","Rawalpindi","CVT, touchscreen audio, rear air vents",7),
            ("Yaris","yaris","Multan","Front airbags, parking camera, traction control",5),
            ("Corolla","corolla","Karachi","CVT, alloy wheels, steering controls",10),
            ("Civic","civic","Lahore","Turbo petrol, sunroof, climate control",6),
            ("Sportage","sportage","Islamabad","Panoramic roof, reverse camera, cruise control",8),
            ("Tucson","tucson","Karachi","SUV, roof rails, dual-zone climate control",7),
            ("Swift","swift","Lahore","Keyless entry, CVT, parking sensors",4)
        };
        var cars = Path.Combine(FileStorage.UploadRoot,"cars");
        Directory.CreateDirectory(cars);
        foreach (var item in catalog)
        {
            using var query = new MySqlCommand("SELECT v.VehicleId,n.GroupDiscountPercent FROM Vehicles v JOIN NewCars n USING(VehicleId) WHERE v.Model=@model ORDER BY v.VehicleId LIMIT 1",c);
            query.Parameters.AddWithValue("@model",item.Model);
            using var row = query.ExecuteReader();
            if (!row.Read()) throw new InvalidOperationException("Missing demo model "+item.Model);
            int id=row.GetInt32(0);
            decimal discount=Convert.ToDecimal(row[1]);
            row.Close();
            if (db.ListCarImages(id).Count==0)
            {
                var img=ImageProcessor.Process(File.ReadAllBytes(Path.Combine(folder,"images",item.Image+".jpg")),false,true);
                if (!img.Ok) throw new InvalidDataException(item.Model+" "+img.Message);
                string name=item.Image+img.Ext;
                File.WriteAllBytes(Path.Combine(cars,name),img.Bytes);
                if (img.ThumbBytes!=null) File.WriteAllBytes(Path.Combine(cars,item.Image+"_thumb.jpg"),img.ThumbBytes);
                using var update=new MySqlCommand("UPDATE Vehicles SET City=@city, Features=@features, PriceSource='Demo only - illustrative price and AI image',PriceDate=UTC_DATE() WHERE VehicleId=@id",c);
                update.Parameters.AddWithValue("@city",item.City);
                update.Parameters.AddWithValue("@features",item.Features);
                update.Parameters.AddWithValue("@id",id);
                update.ExecuteNonQuery();
                db.InsertCarImage(id,name,img.ContentType,img.Bytes.Length,"cars/"+name,img.Sha256);
            }
            if (Count($"SELECT COUNT(*) FROM GroupDeals WHERE VehicleId={id} AND Status IN ('Open','PriceLocked') AND DeadlineDate>=UTC_DATE()")==0)
                db.InsertDeal(id,null,item.Target,DateTime.UtcNow.AddDays(7+id).ToString("yyyy-MM-dd"),discount);
        }
        foreach (var table in new[]{"Vehicles","CarImages","GroupDeals","Bookings"})
            Console.WriteLine($"{table}  {Count("SELECT COUNT(*) FROM "+table)}");
    }
}
