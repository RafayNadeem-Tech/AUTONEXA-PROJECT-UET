## Try the sample used-car walkthrough on Windows

This optional demo uses ten illustrated used vehicles, TEST sample used-car asking prices and one open group per vehicle. All photos are AI-generated illustrations. Specifications and prices are for testing. Use fictional buyer details and no real identity documents, payments or bank information.

1. Install .NET 11, MySQL Server 8.0 in its default Program Files location and Android platform-tools. Use a short local project path. Install the Debug APK and connect one unlocked phone with USB debugging authorized.
2. From the repository root in PowerShell, run `.\4-REVIEW-DEMO.ps1`. Wait for the backend to listen on 127.0.0.1:5091. Leave this window open. The demo starts a local API. On the first run enter the MySQL root password in mysql.exe to create a new autonexa_demo schema on MySQL80 (127.0.0.1 port 3306). If that schema already exists setup stops. The runner uses its own schema-only login protected by Windows DPAPI. Keep the same Windows profile and project folder.
3. Select Use USB on the login page. Create a buyer with a fictional address ending in @example.test. The local mailbox writes the latest six-digit code to `demo/data3306/inbox.txt` on the PC. Reopen it for each login or resend. It sends no internet email.
4. In Deals, open the Swift and check the four-seat target. In Cars, search for Civic, open the photo and compare two vehicles. Review the Saved tab and the language settings in Profile. A reserved seat stays pending until verified. Nothing is actually paid.
5. Stop the demo with Ctrl+C in its terminal. If the cable was reconnected, run `.\2-CONNECT-PHONE.ps1 -BackendPort 5091 -Watch` again while the demo is running. For the normal server, restart the usual USB script.

MySQL80 retains the demo schema. Processed photos, local test mailbox and Windows-protected demo login stay under the ignored demo/data3306 folder. Keep that folder private and reuse the same checkout for later reviews. Demo source images live in demo/images. The normal server does not load any demo assets automatically.
