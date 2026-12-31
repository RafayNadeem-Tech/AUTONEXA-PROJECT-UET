# AutoNexa Feature Check Guide

This guide is in very easy English.
Use it to test the app after cloning the repo.
Use it to show the app to sir.
Use it to answer viva questions.

Basic idea: good-condition used cars at a good price below market average.
Car cards show year, variant, engine cc, transmission and fuel.
Detail also shows city, mileage and condition.

**Important:** All prices in the test data are TEST prices.
They are only for checking the app.
Admin must verify a real price before a real deal.
Do not use real money in the test.

---

## 0. Clone and check the computer

Use PowerShell. The prompt starts with `PS`.
If it does not, type `powershell` and press Enter.
Clone to a short path on a drive with free space:

```powershell
git clone https://github.com/RafayNadeem-Tech/AUTONEXA-PROJECT-UET.git E:\AutoNexa_Updated
cd E:\AutoNexa_Updated
Set-ExecutionPolicy -Scope Process Bypass -Force
.\0-CHECK-SETUP.ps1
```

Fix every `[MISSING]` line. The check asks no passwords.
Four passwords: 1 = MySQL root, 2 = `autonexa_app` database,
3 = 16-letter Gmail App Password, 4 = Admin app login.
Do not mix them. Full error table is in README Troubleshooting.

Common errors in short:

- `git not recognized`: install Git for Windows with PATH option.
- Script blocked: run the `Set-ExecutionPolicy` line above.
- `Couldn't find a project to run`: use `.\1-START-BACKEND.ps1`.
- Terminal closed, backend stopped: run `.\1-START-BACKEND.ps1`
  again and type Password 2 + Password 3.
- Phone cannot reach server: same Wi-Fi, backend window open,
  Wi-Fi IP (not Ethernet) in app Login gear settings, firewall
  TCP 5080 allowed, phone browser health test shows OK.
- Buyer OTP not received but Admin OTP works: email already in
  database or CNIC already used. Use new email, CNIC empty.

## 1. Set up test data and the test buyer

First create the MySQL database `autonexa` from the schema file,
and create the `autonexa_app` database user (README steps 1-2).
Admin is created by the setup script if it does not exist yet.

Fresh clone flow: clone, schema, setup script asks passwords,
passwords are hashed into the database, start backend, login.
Passwords are never in the repo.
Gmail SMTP settings are already in the repo start script.
You only type passwords when you start the backend.

Then open PowerShell in the repo root and run:

```powershell
Set-ExecutionPolicy -Scope Process Bypass -Force
.\5-SETUP-TEST-DATA.ps1
```

The script asks, in order:

1. **Password 2** — the `autonexa_app` project-database password.
   It is not the MySQL root password.
   It is not the Gmail App Password.
   It is not the Admin login password.
2. **Admin password (only if no Admin exists)** — Admin email is
   `autonexa.official.pk@gmail.com`. Choose Password 4 and type it
   twice. Write it in your diary.
3. **Test buyer email** — type your real email.
   The login OTP will come to this email.
4. **Test buyer password** — choose a strong password.
   Type it twice. Write it in your diary.
   It must not contain the word `Test` or your email name.

No password is stored in the repo. You type passwords at setup
time. The backend hashes them into the database.
Sample account passwords are generated on your computer, printed
once, and saved in `TEST-ACCOUNTS.txt`. Never commit or share
that file. Sample login OTP: start the backend with
`AUTONEXA_LOCAL_TEST_OTP=true` and read the OTP from the backend
console. This is local test only. Real accounts get OTP by email.

Wait for the result tables. They must show:

- `Vehicles` = **28**
- `TestCarImages` = **28**
- `OpenTestGroupDeals` = **15**
- `FavouriteCars` = **2**, `WishlistDeals` = **2**
- `SavedSearches` = **1**, `PendingBookings` = **1**

The script is safe to run twice.
The second run makes no duplicates and does not change the
test buyer password.
Forgot the test buyer password? Run:

```powershell
.\5-SETUP-TEST-DATA.ps1 -ResetTestBuyerPassword
```

Type `RESET` when it asks. Already have your own buyer account? Run `.\5-SETUP-TEST-DATA.ps1 -SkipTestBuyer` instead - no test buyer prompt, everything else still created.

Then start the backend:

```powershell
.\1-START-BACKEND.ps1
```

Type only two passwords, hidden:

1. **Password 2** - the `autonexa_app` project-database password.
2. **Password 3** - the 16-letter Gmail App Password, no spaces.

Gmail host, port and email are already set in the script.
Keep that window open. The system is ready when it shows
listening on `http://0.0.0.0:5080`.

What the setup adds:

- Real pictures for the cars. Sources and licences are in
  `database\test-data\CREDITS.md`.
- 10 new TEST cars: Alto, Cultus, Wagon R, City, Yaris, Corolla,
  Civic, Sportage, Tucson and Swift, with city, colour and features.
- 3 used TEST cars: Mehran 2001, Corolla 2017 and Bolan 1997,
  with mileage, condition and number of owners.
- 15 open TEST group deals with target, deadline and saving
  (7 catalogue deals + 8 dealer deals), and 15 dealer cars,
  so 28 TEST cars in total.
- One test Buyer with fictional name and phone, already verified.
  Its sample identity status is set to Verified so Join Deal can be
  checked. No CNIC is stored and NADRA checking is not live.
- Sample buyer data: favourite cars, wishlist deals, one saved
  search, one TokenPending Corolla booking, one support ticket
  with reply, notifications, a referral code, and TEST
  inspection reports.
- 37 sample accounts: 15 dealers and 18 sample buyers
  (buyer01 to buyer18), plus named verified, pending-identity,
  inactive and new buyers. Bookings are waiting-confirm,
  confirmed and cancelled, across catalogue and dealer deals.
- Every dealer has own car(s). Approved dealers have own group
  deals and pending quotes. Pending dealers wait for Admin
  approval. One dealer application is rejected. One dealer is
  inactive.
- No real CNIC, no bank details, no verified payment and no
  receipt. No money is marked paid.

Then:

1. Start or restart the backend. Keep its window open.
2. Build and install the app, or connect the phone by USB/Wi-Fi.
3. Open the app. Login as the **test buyer** with your chosen
   email and password. Type the OTP from your email.
4. Check **Cars** for real pictures and **Deals** for the
   15 TEST deals. Check **My Bookings**, **Wishlist**,
   **Notifications** and **Support** for the sample data.

---

## Scenario map: which account checks which feature

Passwords are in `TEST-ACCOUNTS.txt` on your computer.
Sample OTP comes in the backend console with
`AUTONEXA_LOCAL_TEST_OTP=true`. Real email accounts get OTP by email.

| Account | State | Check this feature |
|---|---|---|
| Admin `autonexa.official.pk@gmail.com` | Only Admin | Admin login OTP, Pending/Verified people, Confirm Join, dealer approval, car approval, refunds, support, audit |
| Test buyer (your real email) | Verified buyer | Normal buyer login by email OTP, wishlist, saved search, Corolla TokenPending booking, support ticket |
| `buyer.verified@sample.autonexa.test` | Verified | Confirmed City join, cancelled Swift booking, wishlist, notifications |
| `buyer.pending@sample.autonexa.test` | Identity Pending | Admin Pending Review list, verify identity, Cultus join waiting confirm |
| `buyer.inactive@sample.autonexa.test` | Inactive | Login must fail. Admin activate, then login works |
| `buyer.new@sample.autonexa.test` | Email not verified, no CNIC | Signup/identity start state. CNIC typing example |
| `buyer01` to `buyer12` | Spread on catalogue deals | Joins queue: TokenPending waits, Confirmed done, Cancelled closed |
| `buyer13` to `buyer18` | Spread on dealer deals | Dealer deal joins in waiting/confirmed/cancelled states |
| Main sample dealer (`-DealerEmail`, default `dealer.approved@sample.autonexa.test`) | Approved dealer | Dealer login, own approved Civic, pending Yaris car, quotes. Change email later with `-DealerEmail real@email.com` |
| `dealer.pending@sample.autonexa.test` | Dealer application Pending | Admin approve/reject dealer |
| `dealer03` to `dealer10` | Approved dealers | Each has own car + own group deal + pending quote. Dealer screens, quotes, negotiations |
| `dealer11` to `dealer13` | Pending approval | Admin dealer queue. Their cars are Pending, buyers cannot see them |
| `dealer14@sample.autonexa.test` | Application Rejected | Rejected dealer cannot act as dealer |
| `dealer15@sample.autonexa.test` | Dealer inactive | Login must fail until Admin activates |

Deal map: catalogue deals are Alto, Cultus, Swift, City, Corolla,
Civic and Sportage. Dealer deals are named
`TEST Dealer03 Suzuki Alto group deal` to
`TEST Dealer10 Hyundai Tucson group deal`.

## 2. Feature checklist

Test one row at a time.
Tick the row only when you see the expected result on your phone.
This guide does not prove any row. Check every row on your phone first.
Rows marked **Check first, do not claim** are not proven yet.
Test them yourself before you tell sir they work.
Do not demo a marked row to sir until it passes on your phone.

| Feature | Where in app | Test steps | Expected result | What to say to sir |
|---|---|---|---|---|
| Admin login and OTP | Login screen | Type Admin email and Password 4. Tap login. Open Gmail. Type the 6-digit OTP in the app. **Check first, do not claim** until you see it work on this phone. | Admin home opens. OTP comes only by email. | "Sir, Admin logs in with password and email OTP." |
| Cars list and pictures | Cars tab | Open Cars. Scroll slowly. | Cars with real pictures, price, city and colour. One sample dealer Yaris waits for Admin approval, so buyers do not see it yet. | "Sir, every car card shows a real picture and price." |
| Search cars | Cars tab, search box | Type `Corolla`. Then clear it. Type `Suzuki`. | Only matching cars show. Clearing shows all cars again. | "Sir, search filters the car list at once." |
| Filter cars | Cars tab, filter options | Choose New, then Used. Choose a city if the option shows. **Check first, do not claim** until you see it work. | New and Used cars both show (28 TEST cars in total). | "Sir, buyers can filter new and used cars." |
| Car detail | Tap any car card | Open Corolla. Read price, features, city and picture. | Detail page shows full car information. | "Sir, one tap opens the full car detail." |
| Compare cars | Cars tab, Compare | Add Corolla and Civic to compare. Open Compare. | Both cars show side by side in one table. | "Sir, buyers can compare two cars side by side." |
| Wishlist and favourites | Wishlist / Favourite cars | Login as test buyer. Open Wishlist and Favourite cars. Corolla and Civic are already saved by the setup script. Add one more and remove it. **Check first, do not claim** until you see it work. | Saved deals and favourite cars show. Add/remove works. | "Sir, buyers can save cars in a wishlist." |
| Deals list | Deals tab | Open Deals. Read target, deadline and saving on each deal. | 15 open TEST deals show. | "Sir, these are open group deals with a target and deadline." |
| Group saving math | Deals tab, Corolla deal | Read normal price and group price. Subtract. | Saving is about Rs 120,000 per car on the TEST Corolla deal. | "Sir, the group price saves about 1.20 lakh per car in this test." |
| Join a deal and booking | My Bookings + Deal detail, Join | Login as test buyer. My Bookings already has one Corolla seat, status TokenPending, from the setup script. Then join one more deal yourself. **Check first, do not claim** until you see it work. | Sample booking shows TokenPending. Your new join creates a second booking. No money is marked paid. | "Sir, joining a deal creates a booking seat for the buyer." |
| No proof upload | My Bookings | Open a TokenPending booking. There is no Upload Proof button. **Check first, do not claim** until you see it. | Next step says Admin will confirm the join. Token stays pending. | "Sir, proof upload is removed for now. Admin confirms the join directly." |
| Admin confirms join | Admin, Joins & Money, Joins | Log in as Admin. Open Joins. Sample buyers wait there. Tap Confirm Join on one. **Check first, do not claim** until you see it work. | Booking becomes Confirmed. Token stays TokenPending. No money is marked paid. No receipt. The join leaves the Joins list. | "Sir, Admin confirms the join. Money is not marked paid yet." |
| Admin cancels booking | Admin, Joins & Money, Joins | Tap Cancel Booking on a sample join. **Check first, do not claim.** | Booking becomes Cancelled. Buyer gets a notification. | "Sir, Admin has full control of bookings." |
| Pending and Verified people | Admin, Users & Identity | Tap Pending Review. Verify one sample person. Then tap Verified People. **Check first, do not claim** until you see it work. | The person moves to Verified People. Verify button is gone there. Verify cannot repeat. | "Sir, pending and verified people are separate lists." |
| Sample accounts | Login screen + TEST-ACCOUNTS.txt | Start backend with `AUTONEXA_LOCAL_TEST_OTP=true`. Login as buyer01 with the password from TEST-ACCOUNTS.txt. Read OTP from backend console. **Check first, do not claim.** | Sample buyer logs in. OTP shows only in backend console, never in app. | "Sir, sample accounts help us check every feature." |
| Forgot password | Login, Forgot password? | Type buyer email. Tap Email Reset OTP. Type OTP from email. Type new strong password twice. Tap Reset Password. Login with new password. Try Resend OTP at once: it must show the wait. **Check first, do not claim** until you see it work. | OTP email arrives. Resend waits 60 seconds with honest message. Password resets. Old password fails, new password logs in. Admin email gets no reset email (terminal-only, page says so). | "Sir, forgot password works by email OTP. Admin recovery is terminal-only." |
| Buyer signup and OTP | Sign Up screen | Create a Buyer with your second email. Type the email OTP. If the first code does not arrive, sign up again with the same email and same password, or tap Resend OTP. | Buyer account is created and verified. A retry with the same password sends a new code. | "Sir, a new buyer verifies the email with OTP." |
| Dealer apply | Profile or Dealer Apply | Log in as Buyer. Open Dealer Apply. Send the form. **Check first, do not claim** until you see it work. | Application goes to Admin for approval. | "Sir, a dealer must apply and wait for Admin approval." |
| Admin approves dealer | Admin, Support or Dealers | Log in as Admin. Open dealer applications. Approve the test dealer. **Check first, do not claim** until you see it work. | Dealer becomes approved. | "Sir, only Admin can approve a dealer." |
| Dealer adds car and picture | Dealer screen, Add Car | Log in as approved Dealer. Add a test car. Upload a picture. **Check first, do not claim.** This was faulty before. | Car waits for Admin approval. It does not show to buyers yet. | "Sir, dealer cars stay pending until Admin approves them." |
| Used cars | Cars tab, Used filter | Open Used. Open Mehran, Corolla 2017 and Bolan. | Mileage, condition and owners show for each used car. | "Sir, used cars show mileage, condition and owners." |
| Installment calculator | Calculator, or car detail | Type price, down payment, months and markup. Tap calculate. | Monthly installment shows. | "Sir, buyers can calculate the monthly installment." |
| Inspection report | Car detail, Inspection | Open the used Corolla 2017. A TEST inspection report is already added. Admin can add a new report from Admin More. **Check first, do not claim** until you see it work. | TEST report shows: 42 of 50 checkpoints, Conditional. | "Sir, inspection results show on the car page." |
| Support ticket | Support screen | Login as test buyer. One TEST ticket with a sample reply is already there. Create one more ticket. Reply as Admin. **Check first, do not claim** until you see it work. | Sample ticket and reply show. New ticket and reply show on both sides. | "Sir, buyers can ask for help inside the app." |
| Notifications and reminders | Notifications screen | Login as test buyer. Two TEST notifications are already there. Join a deal and check again. **Check first, do not claim.** Push notification is not proven. | TEST notifications show. New actions add new rows. | "Sir, the app keeps notifications for the user." |
| Urdu language | Profile or Appearance, Language | Change language to Urdu. Open Cars and Deals. Change back to English. **Check first, do not claim** until you see it work. | Main labels change to Urdu. | "Sir, the app also supports Urdu labels." |
| Light and dark theme | Appearance, Theme | Change Light to Dark. Check every area. Change back to Light. **Check first, do not claim.** The app closed on theme switch before. | Whole app changes colour together. App does not close. | "Sir, the app has a light theme and a dark theme." |
| CNIC typing | Sign Up or Profile, Identity | Type 13 digits only, for example 3520212345671. Do not type dashes. **Check first, do not claim** until you see it work. | Field shows 35202-1234567-1. Dashes come automatically. Wrong length shows an easy example message. | "Sir, CNIC dashes come automatically. The buyer types digits only." |
| CNIC and phone identity | Profile, Identity | Open Identity. Read the status. Do not type a real CNIC for a test. **Check first, do not claim.** NADRA verification is not live. | Identity status shows. No plain CNIC shows. | "Sir, identity is stored safely. NADRA checking needs a live service." |
| Refund request | My Bookings, Refund | Open a test booking. Look for Refund. Do not use real bank details. **Check first, do not claim.** | Refund request waits for Admin. | "Sir, a buyer can request a refund. Admin checks it first." |
| Agreement and terms | Deal detail or Profile | Open Terms or Agreement. Read the rules. **Check first, do not claim** until you see it. | Terms and deal rules show in the app. | "Sir, the deal rules are clear before joining." |
| Delivery tracking | My Bookings, Delivery | Open a confirmed test booking. Look for delivery status. **Check first, do not claim.** | Delivery status shows for the booking. | "Sir, the buyer can see the delivery status." |
| Referral | Profile, Referral | Login as test buyer. Open Referral. Read your code. It was created with the account. **Check first, do not claim** until you see it. | A referral code shows. | "Sir, a user can invite friends with a code." |
| Audit record | Admin, Audit or More | Do one Admin action. Open Audit. **Check first, do not claim** until you see it. | The action shows with date and time. | "Sir, Admin actions are recorded." |
| Workbench live rows | MySQL Workbench on PC | Do one action in the app. Refresh the table in Workbench. See table names below. | A new or changed row shows in MySQL. | "Sir, the app, backend and MySQL are connected live." |
| Only one Admin | Sign Up screen and database | Check Sign Up. There is no Create Admin option. In Workbench, count Admin rows in `Users`. | No buyer can create an Admin. Only one Admin exists. | "Sir, Admin is created only from the terminal, never in the app." |
| OTP safety | Login and Sign Up | Ask for OTP. Check the app screen and the email. | OTP shows only in email. It never shows in the app. | "Sir, the OTP is never shown inside the app." |
| Phone and database safety | Backend window and code | Show the backend listening line. Show the database line. | Phone talks to backend on port 5080. Backend talks to MySQL. | "Sir, the phone never connects directly to MySQL." |

### Workbench table for each action

Open MySQL Workbench.
Open the `autonexa` database.
Run `SELECT * FROM table_name;` and refresh after the app action.

| App action | MySQL table to show |
|---|---|
| See cars | `Vehicles`, `NewCars`, `UsedCars` |
| See car pictures | `CarImages` |
| See group deals | `GroupDeals` |
| Buyer signup | `Users`, `Buyers` |
| Login OTP | `OtpCodes`, `Sessions` |
| Join a deal | `Bookings` |
| Token | `Tokens` |
| Admin confirms join | `Bookings`, `Tokens`, `Payments` (token stays pending) |
| Dealer apply and approve | `DealerApplications`, `Dealers` |
| Wishlist | `Wishlist` or `FavouriteCars` |
| Support ticket | `SupportTickets`, `TicketReplies` |
| Notifications | `Notifications` |
| Inspection report | `Inspections` |
| Admin actions record | `AuditLog` |

---

## 3. Two-minute demo for sir

Before the demo, test login, Cars and Deals on your phone one time.
If OTP or pictures fail, fix that first. Do not start the demo.
Do the demo in this order.
Keep it slow and simple.

1. **Login (20 seconds).**
   "Sir, this is AutoNexa, a used-car group buying system."
   Log in as Admin. Show the OTP email.
   "Admin is created only from the terminal. OTP comes only by email."
2. **Cars (30 seconds).**
   Open Cars. Scroll the real pictures.
   Search `Corolla`. Open the Corolla detail.
   "Buyers search used cars and see year, mileage, condition and a real picture. Inspection is important before buying."
3. **Compare (15 seconds).**
   Compare Corolla and Civic.
   "Buyers compare cars side by side."
4. **Deals (30 seconds).**
   Open Deals. Open the Corolla group deal.
   "Five buyers join one deal. The group price saves about 1.20 lakh per car in this test data."
   Show target and deadline.
5. **Used cars (10 seconds).**
   Show Used cars. Open the 2017 Corolla.
   "Used cars show mileage, condition and owners."
6. **Database (15 seconds).**
   Show MySQL Workbench. Refresh `Vehicles` and `GroupDeals`.
   "The phone talks to the C# backend. The backend talks to MySQL. The phone never connects to MySQL directly."

Do not demo theme switching, dealer picture upload or admin picture editing to sir until you have tested them on your phone first.
Do not claim real prices, real money, push notifications or public launch.
Say clearly: "Sir, prices in this demo are test prices. Admin verifies the real price before a real deal."

---

## 4. Viva questions and simple answers

**Q: What is AutoNexa?**
A: AutoNexa is a used-car group buying system. Many buyers join one deal for a good-condition used car. A new car company price is fixed, so discount is difficult. Used-car price can be bargained with good dealers, so the group can get a better price. Inspection is important before buying.

**Q: Which languages did you use?**
A: C# for logic. XAML for mobile screens. SQL for the database. JSON for data between app and backend.

**Q: Which framework and database?**
A: .NET MAUI for the Android app. ASP.NET Core for the backend. MySQL for the database. MySQL Workbench shows the tables.

**Q: How does the phone reach the database?**
A: The phone never reaches the database directly. The phone calls the backend on port 5080. The backend connects to MySQL on the same computer.

**Q: Why is this safe?**
A: MySQL port 3306 is not open to the phone. Only the backend can use the database password. Passwords are stored as hashes, not plain text.

**Q: How many tables are there?**
A: There are 32 tables. Sixteen are from the proposal. Sixteen are extra tables for OTP, sessions, pictures, support and security.

**Q: Where are cars and deals stored?**
A: Cars are in the `Vehicles` table. Used-car mileage and condition are in `UsedCars`. `NewCars` table and class stay for the OOP design, but AutoNexa listings and deals are used cars. Group deals are in `GroupDeals`. Pictures are in `CarImages`.

**Q: What is inheritance in your project?**
A: Buyer, Dealer and Admin come from the User class. NewCar and UsedCar come from the Vehicle class. They share common properties and add their own.

**Q: What is encapsulation in your project?**
A: Private data stays inside the class. For example, the password hash is private. Other code uses safe methods to check a password.

**Q: What is polymorphism in your project?**
A: The same method can work in different ways. For example, price calculation is different for a new car and a used car.

**Q: What is composition in your project?**
A: A GroupDeal contains a Vehicle, Bookings and Quotes. One big object is made of smaller objects.

**Q: How many model classes are there?**
A: The proposal design has 19 classes. The current backend Models folder has 18 model class files. We will count them with sir. I will not argue the number.

**Q: Which interfaces did you use?**
A: `IVerifiable` for things that can be verified. `IPriceCalculable` for things that can calculate a price.

**Q: How does OTP work?**
A: The backend makes a 6-digit code. It sends the code by Gmail SMTP email. The user types the code in the app. The code is never shown in the app.

**Q: Who can become Admin?**
A: Only one Admin exists. Admin is created from the terminal on the server. No one can create an Admin inside the app. The database also blocks a second Admin.

**Q: How does group saving work?**
A: A deal has a normal price and a group price. Saving is normal price minus group price. The deal also has a target group size and a deadline.

**Q: When is money marked paid?**
A: Not yet. Proof upload is removed for now. Admin confirms the join directly. The token stays pending and no money is marked paid until a payment method is added back.

**Q: What happens to a dealer car?**
A: A dealer car starts as Pending. Buyers cannot see it. Admin approves it first. Then it shows in Cars.

**Q: Are the prices real?**
A: No. Demo prices are test prices and are marked TEST DATA. Admin must verify the real price before a real deal.

**Q: Is the app ready for public launch and real money?**
A: Not yet. It is a local demo. Public launch needs HTTPS hosting, a domain, legal review and more security testing.

**Q: What will you add next?**
A: Hosted HTTPS backend, real dealer prices, verified inspection partners and push notifications after proper testing.


## Single Cars page (separate from group deals)

Single Cars tab is like a normal used-car marketplace: dealer taps
**Add Single Car + Pictures**, adds price, year, engine cc, fuel,
transmission, mileage, condition, city and pictures. The car stays
hidden until Admin approves it. Buyer opens Single Cars, opens detail,
and taps **Enquire / Buy Single**; this sends an enquiry ticket.
No money is paid in the app for a single car. Group Deals tab stays
separate for group bargaining.
