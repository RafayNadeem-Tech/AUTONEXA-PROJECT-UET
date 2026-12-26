# AutoNexa v4 Security + Performance Fixes (22 Dec 2026 report)

Plain map of every penetration-test finding to its fix in code, or to the
hosting-only list when code alone cannot finish it. Nothing here claims
hosting, email delivery, push, SMS, NADRA or a payment gateway is live.

## High (7)

- H1 Login OTP without password: login/delete OTP is bound to an attempt
  id created only after the password check. Public resend for Login
  creates no OTP. Password-reset/signup OTPs are attempt-bound too, and
  one attempt can never invalidate another attempt's code.
- H3 Dealer repricing live deal: deal snapshots price + car name at
  creation; joining pauses when the car is not Approved/available;
  dealer edit/picture changes and Admin hide/reject are blocked while a
  live deal exists.
- H4 PKR 1 pay-order: server computes exact amount (locked price minus
  held token), rejects every other amount, one pending pay-order per
  booking (new record replaces old), proof is bound to that exact
  payment + expected amount at upload and re-checked at verification.
- H5 Cancel after Confirmed: buyer self-cancel only before price lock;
  after that a cancellation request goes to Admin (Money > Cancels).
  Delivery stage needs a Confirmed booking and moves one step at a time.
- H6 No non-auth limits: global rate limits (read/write 60/min,
  public by IP, authenticated by validated user - fake tokens cannot
  mint a fresh bucket),
  upload 10/10min per IP+token) plus quotas: proofs 5 pending/20 per
  booking, dealer documents 20, tickets 10/day, replies 50/day, saved
  searches 20 (query 500 chars), dealer pending cars 10, favourites/
  wishlist 200, stored-upload cap `AUTONEXA_MAX_UPLOAD_MB`, field-length
  caps on every user-typed field.
- H7 OTP email bombing: per-account caps across all purposes
  (5/hour, 10/day), 60-second resend cooldown inside one attempt,
  attempt binding. CAPTCHA/proof-of-work and a bigger email provider
  are hosting choices (see below).
- H8 X-Forwarded-For spoofing: forwarded headers trusted only from
  `AUTONEXA_TRUSTED_PROXY_IPS` (exact IP/CIDR), ForwardLimit=1;
  production refuses trust-proxy without the list. Per-account OTP and
  lockout limits also apply even if an IP is spoofed.

## Medium (16, including downgraded H2)

- H2/Medium races: OTP check and failed-login counters are atomic
  (BEGIN IMMEDIATE / single-statement increments); max 3 OTP guesses.
- M1 Pending-car leaks: image file, inspection and favourites enforce
  Approved/available; hidden-car pictures need owner/Admin login or a
  signed expiring URL; private cache for hidden cars.
- M2 State machines: refund rejection allows buyer re-request; dealer
  application review is Pending-only; Admin cannot submit/be approved
  as dealer; demotion only when no approved application remains.
- M3 Enumeration/squatting: generic signup/CNIC/resend replies, dummy
  PBKDF2 timing for unknown emails, unverified accounts expire in 72h
  releasing email/CNIC.
- M4 Lockout DoS: lockout is account+IP pair (5 fails = that network
  locked 15 min), owner alert notification, terminal `unlock-account`.
- M5 Seat squatting: unpaid TokenPending seats expire after 48h
  (pending proof extends review window), wishlist buyers notified.
- M6 Weak quotes: 50% discount floor on submit/edit/accept; price lock
  needs a full group or an Admin override reason written to audit log.
- M7 Deletion retention: refund/payment/cancellation bank fields
  scrubbed, dealer cars hidden/rejected with pictures deleted, quotes
  notes cleared; only anonymised amount/status records remain.
- M8 Proof trust: SHA-256 stored, duplicate warning for Admin, exact
  duplicate verified for another booking can never verify again,
  pending caps, stale proofs auto-rejected, expected amount shown.
- M9 Session/device: 24h sliding session, 7-day absolute cap; no user
  JSON in plain Preferences; proof viewer uses random cache name,
  deletes it on exit, and sets FLAG_SECURE (no screenshots).
- M10 Data at rest: production requires `AUTONEXA_HASH_PEPPER` from the
  secret store (no pepper file), explicit DB/upload paths outside web
  root, refund bank account numbers AES-256-GCM encrypted at rest
  (old plaintext rows encrypted at startup). Full-disk/SQLCipher
  encryption and encrypted backups are hosting duties.
- M11 Huge passwords: >128 chars rejected before hashing everywhere.
- M12 Unbounded lists: tickets/proofs/refunds/dealer applications/
  quotes/dealer cars/bookings all paginated (default 20, max 50),
  WHERE-id lookups, one-query ticket replies, missing indexes added.
- M13 Dealer checks: approved dealer application required for dealer
  cars and car pictures; documents require the user's own application.
- M14 Headers/transport: HSTS (secure/production), CSP, Permissions-
  Policy, no Server header, production AllowedHosts must be the real
  domain, optional HTTPS redirect. TLS itself is hosting.
- M15 Audit: hashed IP + user-agent on audit rows; login success/fail,
  OTP request/resend/verify-fail, password reset, proof/document view
  and refund-account view are audited.

## Low (7)

- L1 Polyglot upload: pictures decoded + re-encoded to JPEG (payloads
  and EXIF stripped, dimension/pixel caps); PDF active content rejected
  and trailing bytes truncated; WebP truncated to declared RIFF size.
- L2 Predictable ids: random referral codes, random receipt suffix,
  owner id/name and dealer id removed from public payloads.
- L3 Error disclosure: JSON error shape for bad requests/unknown routes,
  generic auth errors, no stack traces.
- L4 Secret footguns: starter script prompts for the App Password
  (visible paste, length 16) and never stores it in a file; docs use
  prompts; sender is `autonexa.official.pk@gmail.com` everywhere.
- L5 SMTP: SSL-off allowed only for a localhost test sink; production/
  Gmail fail closed; password length value is no longer logged.
- L6 Android release: cleartext only in Debug Wi-Fi/USB demo config; Release cleartext off, fixed HTTPS,
  Release BaseUrl placeholder fails safe until the real HTTPS domain is
  set, signed Release APK for direct sharing. Certificate pinning
  needs the real domain/certificate (hosting step).
- L7 Misc: random referral codes + auth rate limits, free-text fields
  cleaned of angle brackets/control chars, reminders/expiry page
  through ALL deals/bookings instead of the first 50.

## Performance

- P-High-1: pagination + WHERE-id + batch replies (see M12). Admin
  tickets page is now at most 50 rows with X-Total-Count.
- P-High-2: car-picture thumbnails (max 800px JPEG) generated on
  upload, list cards use thumbnails, detail gallery uses full picture,
  ETag/If-None-Match returns 304; approved-car pictures cache only
  5 minutes with must-revalidate (never immutable/day-long), so hiding
  a car stops its picture being served from cache quickly.
  Old pictures without a thumbnail file fall back to the original
  (disclosed) and gain 304 caching; re-uploading creates the thumbnail.
- P-Med-1: FTS5 car search index (prefix match) + 100-char search cap,
  LIKE fallback; user/deal indexes added.
- P-Med-2: WAL set once, stats in one query, session+user in one JOIN.
- P-Med-3: MeasureFirstItem only on uniform lists (pictures, payments,
  audit, documents). Variable-height cards keep MeasureAllItems on
  purpose: MeasureFirstItem would clip taller cards. Main lists already
  prefetch with RemainingItemsThreshold and page size 20.
- P-Med-4: `GET /api/cars/{id}/deals` (+ `?vehicleId=`), isFavourite /
  isWishlisted inside list responses; extra favourite-ids calls removed.
- P-Med-5: slim list DTOs for cars; gzip already on (keep it at proxy).
- P-Low-1: Docker publish uses ReadyToRun; keep one warm instance on
  the host instead of scale-to-zero. Measure signed APK size on the PC.
- P-Low-2: indexes for OTP, payments, proofs, refunds, tickets,
  replies, dealer applications/documents, saved searches, deals by car.
- P-Low-3: versioned Android cache files; catalogue ETag/304 support.

## Hosting-only (code cannot finish these)

HTTPS domain + proxy (HSTS, XFF behaviour test, backend port private),
secret store values, persistent volume + encrypted tested backups,
email provider quota/SPF/DKIM, CAPTCHA if abuse appears, monitoring/
alerts, Release BaseUrl + signed APK + keystore backup, certificate
pinning values, privacy/terms/refund policy pages, legal/trademark.
See docs/BACKEND_DEPLOYMENT.md for the checklist.
