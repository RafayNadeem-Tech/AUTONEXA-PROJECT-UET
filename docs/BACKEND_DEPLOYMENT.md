# Backend Deployment - Honest Checklist

Backend code is ready to deploy, but hosting is not connected by code alone.
Production mode (`AUTONEXA_ENVIRONMENT=Production`) refuses to start when
the safety settings below are missing. That is intentional (fail closed).

## Required before public users

1. HTTPS domain for API, e.g. `https://api.your-domain.com`, with HSTS at
   the proxy. The HTTPS proxy is the ONLY public ingress; backend port
   5080 must never be reachable directly from the internet.
2. Private MySQL 8.0 (database `autonexa`, schema in
   `database/autonexa_mysql_schema.sql`) reachable only by the backend;
   never expose port 3306 publicly. Persistent uploads volume OUTSIDE
   any web root, restrictive permissions. Daily encrypted backups
   (MySQL dump + uploads) with a tested restore. Pepper backed up
   separately.
3. Server secret store (never zip/Git/script/chat):
   `AUTONEXA_HASH_PEPPER` (32+ random chars, SAME value forever),
   SMTP App Password for sender `autonexa.official.pk@gmail.com`.
   `AUTONEXA_MYSQL_CONNECTION` (SslMode=Required, no
   AllowPublicKeyRetrieval) and `AUTONEXA_UPLOAD_DIR` set explicitly.
4. `AllowedHosts` = real API domain (not `*`).
5. Proxy headers: `AUTONEXA_TRUST_PROXY=true` ONLY with
   `AUTONEXA_TRUSTED_PROXY_IPS` naming the exact proxy IP/CIDR, and test
   that the proxy overwrites/appends `X-Forwarded-For` correctly.
   Optional `AUTONEXA_HTTPS_REDIRECT=true` behind the proxy.
6. Create single Admin from server terminal (`create-admin`), never in app.
   Change any password that was ever visible in a screenshot.
7. Replace Release `ApiSettings` placeholder with real HTTPS domain,
   rebuild signed Release APK (direct sharing, not Play), test install
   on a phone that never had the Debug build.
8. Email quota: Gmail SMTP is about 500 sends/day. Monitor OTP volume;
   move to a transactional email provider with SPF/DKIM before growth.
9. Monitor: auth failures, OTP volume, disk usage (`AUTONEXA_MAX_UPLOAD_MB`
   caps stored uploads, default 2048), 5xx rate, backup success.
10. Test health, Admin login OTP, car picture upload/thumbnail, proof
    upload/verify, refund flow, cancellation request, backup restore.
11. Privacy/terms/refund policy pages matching the real manual-proof flow.

## Not included automatically

Domain purchase, hosting account/payment, Gmail App Password creation,
CAPTCHA provider, Firebase push, payment gateway, SMS, NADRA API,
legal contracts, certificate pinning values (need the real domain/cert).
