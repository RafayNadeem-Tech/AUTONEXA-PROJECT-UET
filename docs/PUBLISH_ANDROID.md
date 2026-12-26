# Publish Android (Direct APK) - Honest Blockers

Rafay decision: publish by sharing a signed Release APK directly
(send/install on any Android phone), not Google Play.

Do not share the Release APK until Rafay verifies the app on a real phone
and these blockers are closed:

- Backend hosted on real HTTPS domain; Release ApiSettings placeholder
  replaced with that domain (app cannot work with the placeholder).
- Real SMTP OTP working from production backend
  (sender `autonexa.official.pk@gmail.com`, App Password in secret store).
- Admin created from terminal; any screenshot-exposed password changed.
- Signed Release APK with keystore backed up safely outside zip/Git.
  Losing the keystore means future APK updates cannot install over old ones.
- Privacy policy / terms / refund rules matching the manual-proof flow.
- Screenshots from the real app with real/approved car pictures and prices.
- Trademark search for AutoNexa name/logo; legal review.
- Support email real and monitored. Do not use example addresses.
- Firebase push, gateway, SMS, NADRA are not live unless separately
  connected and tested; do not claim them.
- Cleartext stays off for real servers (network_security_config allows
  http only in Debug builds for laptop Wi-Fi/USB demo; Release cleartext off).

Debug USB test is not a publish build. Release must use HTTPS, not localhost.
