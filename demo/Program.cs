using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;
using MySqlConnector;

var root = Directory.GetCurrentDirectory();
if (!File.Exists("Demo.csproj")) throw new Exception("Run from the demo directory.");
var home = Path.Combine(root,"data3306");
Directory.CreateDirectory(home);
var account=Environment.GetEnvironmentVariable("AN_DEMO_USER");
var pass=Environment.GetEnvironmentVariable("AN_DEMO_PASS");
if (string.IsNullOrEmpty(account) || !Regex.IsMatch(account, "^an_demo_[0-9a-f]{10}$") || string.IsNullOrEmpty(pass))
    throw new Exception("Use 4-REVIEW-DEMO.ps1 to start the local demo.");
var connection=new MySqlConnectionStringBuilder {
    Server="127.0.0.1",Port=3306,Database="autonexa_demo",UserID=account,Password=pass,
    SslMode=MySqlSslMode.Required,ConnectionTimeout=5
}.ConnectionString;
Environment.SetEnvironmentVariable("AN_DEMO_PASS",null);
Environment.SetEnvironmentVariable("AN_DEMO_USER",null);
using var guard = new FileStream(Path.Combine(home,"running.lock"),FileMode.OpenOrCreate,FileAccess.Write,FileShare.None);
var stop = Path.Combine(home,"stop");
if (File.Exists(stop)) File.Delete(stop);
bool done=false;
Console.CancelKeyPress += (_,e)=>{e.Cancel=true;done=true;};
var mail=new TcpListener(IPAddress.Loopback,25291);
mail.Start();
_ = Task.Run(async () => {
    while (!done)
    {
        using var client=await mail.AcceptTcpClientAsync();
        try {
            var stream=client.GetStream();
            using var reader=new StreamReader(stream);
            using var writer=new StreamWriter(stream){AutoFlush=true,NewLine="\r\n"};
            await writer.WriteLineAsync("220 AutoNexa local test mailbox");
            bool body=false;
            while (await reader.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(10)) is string line)
            {
                if (body && line!=".") {
                    var code=Regex.Match(line,@"Your AutoNexa OTP code is: (\d{6})");
                    if (code.Success) {
                        File.WriteAllText(Path.Combine(home,"inbox.txt"),code.Groups[1].Value);
                        Console.WriteLine("New test message. Open demo/data3306/inbox.txt on this computer.");
                    }
                    continue;
                }
                if (line=="QUIT"){await writer.WriteLineAsync("221 bye");break;}
                body=line=="DATA";
                await writer.WriteLineAsync(body?"354 go":"250 OK");
            }
        } catch (Exception ex){Console.WriteLine("Local mailbox: "+ex.GetType().Name);}
    }
});
Process api=null;
try {
    Environment.SetEnvironmentVariable("AUTONEXA_UPLOAD_DIR",Path.Combine(home,"uploads"));
    Environment.SetEnvironmentVariable("AUTONEXA_DATA_DIR",home);
    Environment.SetEnvironmentVariable("AUTONEXA_HASH_PEPPER",null);
    Showroom.Seed(connection,root);
    var psi=new ProcessStartInfo("dotnet"){WorkingDirectory=home,UseShellExecute=false};
    psi.ArgumentList.Add(Path.GetFullPath("../src/AutoNexaBackend/bin/Debug/net11.0/AutoNexaBackend.dll"));
    psi.Environment["AUTONEXA_MYSQL_CONNECTION"]=connection;
    psi.Environment["AUTONEXA_URLS"]="http://127.0.0.1:5091";
    psi.Environment["AUTONEXA_SMTP_HOST"]="127.0.0.1";
    psi.Environment["AUTONEXA_SMTP_PORT"]="25291";
    psi.Environment["AUTONEXA_SMTP_SSL"]="false";
    psi.Environment["AUTONEXA_SMTP_USER"]=psi.Environment["AUTONEXA_SMTP_FROM"]="demo@example.test";
    psi.Environment["AUTONEXA_SMTP_PASSWORD"]=Guid.NewGuid().ToString();
    psi.Environment["AUTONEXA_ENVIRONMENT"]=psi.Environment["ASPNETCORE_ENVIRONMENT"]="Development";
    api=Process.Start(psi);
    Console.WriteLine("Local demo only. Use fictional data. Press Ctrl+C to stop.");
    while(!done && !File.Exists(stop) && !api.HasExited) Thread.Sleep(500);
} finally {
    done=true;
    mail.Stop();
    if(api is {HasExited:false}) api.Kill();
    File.Delete(Path.Combine(home,"inbox.txt"));
}
