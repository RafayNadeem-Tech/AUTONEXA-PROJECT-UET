# AutoNexa v4 Audit-Fix Checklist (52 Mistakes)

Status meaning: Fixed = code + evidence; Partial = code improved but device/external/legal work remains; External = needs Rafay account/hosting/service.

| ID | v3 mistake | v4 status | Evidence |
|---|---|---|---|
| C1 | Create Admin public | Fixed | SetupAdminPage deleted; no public setup endpoint; terminal create-admin only; API tests 01-06. |
| C2 | App cannot talk to real server / placeholder IP | Partial / external | Debug localhost USB + adb reverse documented; Release HTTPS placeholder must be replaced after hosting/domain. Hosting not connected. |
| C3 | Token money fake Completed + receipt | Fixed | Join=TokenPending, no receipt; proof verify -> Held + receipt. API tests 35-38,45-46. |
| C4 | Email OTP single point + setup burden | Partial / external | Buyer-safe errors, Admin test email, SMTP env docs. Gmail App Password/domain email/SPF/DKIM still external. |
| C5 | No forgot password | Fixed | Forgot/reset OTP for Buyer/Dealer; Admin terminal reset; sessions revoked. API tests 72-75. |
| H1 | Cars header eats screen, no collapse | Fixed in code; device check pending | Collapsing Cars/Deals headers, live search, chips. Visual height needs Rafay phone check. |
| H2 | No real car pictures / Admin cannot add | Fixed | Admin add/edit car + gallery upload/main/delete; backend storage/serving; big pictures. API tests 17-22. |
| H3 | Car drawing invisible dark theme | Fixed | Real photos first; visible Golden Apex placeholder only when no picture. |
| H4 | Brown theme disliked / no rich colour meaning | Fixed | Golden Apex tokens; green/yellow/red semantic rules in design + DTO/status colours. |
| H5 | Admin one mega-scroll | Fixed | Admin hub + Money/Cars&Deals/Users/Support/More pages; section loads on open. |
| H6 | Profile mega-scroll | Fixed | Profile hub + Identity/Dealer/Appearance/Security sub-pages. |
| H7 | Lists cannot recycle | Mostly fixed | CollectionView for main/Admin lists; some nested detail lists remain partial for smoothness. |
| H8 | Reload everything, no cache/cancel/guard | Mostly fixed | Cache stale-while-revalidate, debounce/cancellation, BusyGuard, parallel loads, section refresh. |
| H9 | Urdu toggle mostly fake / no RTL | Partial | Expanded Urdu keys + RTL + instant shell rebuild; server messages remain English and app/docs say so. |
| H10 | Theme toggle holes | Fixed in code; device check pending | System/Dark/Light, nav recolour, Golden Apex icons/placeholder, semantic password colours. |
| H11 | No paging | Mostly fixed | Server paging capped 50 on large lists; app load-more on key lists; some Admin queues first page only. |
| H12 | Money not transactional / races | Fixed | Transactions, unique indexes, WAL/busy_timeout/FK, concurrent last-seat API test 63. |
| H13 | Admin verifies proof blind / base64 | Fixed | Multipart proof upload, magic-byte check, Admin proof viewer/download. API tests 40-45. |
| H14 | Verification manual-click / prices not verified | Partial / external | Dealer documents + Admin view, price source/date, honest not-NADRA labels. NADRA/dealer contracts external. |
| H15 | Push/gateway/SMS/NADRA not live; reminders manual | Partial / external | Scheduled in-app reminders + Admin run + unread badge. Firebase/gateway/SMS/NADRA not connected. |
| H16 | Old build base / obsolete warnings | Fixed in code; PC build pending | net11.0-android, SupportedOS 24, Compatibility removed, obsolete patterns grep clean. MAUI build needs Rafay PC. |
| M1 | Double titles | Mostly fixed | Duplicate eyebrows/titles reduced; detail/Admin pages keep one clear heading. |
| M2 | Cards text-heavy picture-light | Fixed in code; device check pending | Big 16:9 pictures, compact text, price hierarchy, progress hero. |
| M3 | Status colour meaning wrong | Fixed | Ui.SetStatus semantic; DTO status/progress/token/refund colours green/yellow/red. |
| M4 | No empty/loading/error design | Mostly fixed | Skeleton/empty/error+Retry/pull refresh on main lists; Admin sections simpler. |
| M5 | Offline error leaks developer text / 401 | Fixed | Short buyer network error, 20s timeout, 401 session-expired to Login. |
| M6 | Pay Order 4 popups | Fixed | PayOrderPage one form + review confirm; ticket reply pages. |
| M7 | Session security gaps | Fixed | Password change/reset revoke sessions, generic login, auth/OTP rate limits. No device list. |
| M8 | OTP/CNIC unsalted SHA-256 | Fixed | HMAC-SHA256 with server pepper + purpose separation. |
| M9 | Public setup state leakage | Fixed | Health only OK; setup endpoint removed; SMTP detail Admin-only. |
| M10 | Search/filter/compare/calculator weak | Fixed | Live search/filter/sort/saved search; compare winner rows; EMI sliders + reducing-balance estimate. |
| M11 | Admin forms typing mistakes | Fixed | Full car form, DatePicker deadline/price date, edit/deactivate, picture upload. |
| M12 | Dealer quote flow confusing | Fixed | QuotePage fixed to tapped deal; edit/withdraw; masked bookings. |
| M13 | Bookings 5 equal buttons / refund wording | Fixed | Next-step text, primary proof action, More sheet, correct refund wording. |
| M14 | Alerts no badge/grouping/deep link | Fixed | Unread tab count, type colour/icon, Today/Earlier, tap related deal/bookings. |
| M15 | Receipt/agreement text only / terms weak | Partial | Receipt share text + payments; agreement honest v4; terms version/headings. PDF/QR/legal review not done. |
| M16 | Accessibility gaps | Partial | 48dp small buttons, wrap rows, semantic descriptions; large-font/TalkBack device pass still needed. |
| M17 | No animations/transitions | Partial | Skeleton/static polish and native transitions; no rich motion system claimed. |
| M18 | Backend scale/ops gaps | Partial / external | WAL, indexes, paging, Docker non-root, deployment docs. Hosting/backup/monitoring external. |
| M19 | No automated tests | Fixed | tests/api_tests.py 80 checks passed in seed-OTP sandbox mode; backend net8 temp build 0 warnings. |
| L1 | Eyebrow labels everywhere | Mostly fixed | Eyebrows removed/reduced on auth/main screens. |
| L2 | Hard-coded font sizes | Mostly fixed | Named styles used; any remaining sizes are layout/icon specific. |
| L3 | Legacy colour aliases | Fixed | Brown/bronze aliases removed; Golden Apex tokens only. |
| L4 | Fixed hex in C# | Partial | Semantic colours centralized in Ui/DTO; theme/nav colours are token-aligned constants. |
| L5 | async void helpers | Partial | Event handlers remain async void as MAUI requires; helpers return Task where practical. |
| L6 | Binding inefficiency / no compiled bindings | Mostly fixed | x:DataType compiled bindings on main/Admin templates; DTO split. |
| L7 | Duplicate code | Partial | SetupAdmin copy deleted; Ui/BusyGuard/ApiClient shared. PasswordPolicy still app+backend by design. |
| L8 | ApiModels one file many DTOs | Fixed | DTOs split one class per file. |
| L9 | Huge files | Partial | Admin split; DatabaseHelper partial V4 added. DatabaseHelper still large for viva teaching. |
| L10 | Wrong comments | Mostly fixed | Comments updated for terminal Admin, HTTPS, Urdu/server English, money honesty. |
| L11 | Small UX copy issues | Mostly fixed | Token choices explained, CNIC example generic, referral honest, calculator labelled estimate. |
| L12 | Branding/store leftovers | Partial / external | Golden Apex kit wired; store example/date removed. Trademark/legal/support/hosting external. |

## Test evidence

- Backend temporary net8 copy build: succeeded, 0 warnings, 0 errors. Deliverable targets net11 for Rafay PC; net11/MAUI build not proven in this VM.
- API tests: 80/80 passed (independent checker rerun; 3 checks added: other-buyer proof view 403, invalid review note cannot verify money, dealer document cannot attach to another user application) with `AUTONEXA_TEST_SEED_OTP=1` because this sandbox blocks dotnet outbound TCP to local SMTP sink. Normal mode reads OTP from local SMTP sink.
- MAUI static validation: 40 XAML files parsed, 36 pages, handlers/navigation/DTO bindings/style keys checked, obsolete pattern grep clean.

## Independent checker fixes (21 Dec 2026)

- Proof/identity review fail-closed: only exact "Verified"/"Rejected" accepted (any other note previously verified).
- Dealer document upload now checks the application belongs to the uploader.
- Account deletion deletes proof/document files via upload-root-safe path (previously relative to working folder, files survived).
- Car gallery multi-upload body limit raised for that Admin path only (10 x 5 MB); global limit stays 6 MB.
- Seed catalogue prices labelled "Sample catalogue - Admin must verify price before a real deal".
- Removed tests/__pycache__ from source and zip.
