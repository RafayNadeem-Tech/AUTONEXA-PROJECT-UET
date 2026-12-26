# Data Safety Notes

Data collected: name, email, phone, password hash, CNIC hash + masked CNIC, booking/deal activity, payment proof files, dealer application/documents, support tickets, notifications, referral code.

OTP, CNIC and session token hashes use server pepper HMAC. Full CNIC is not stored. Payment proof/dealer documents are private files served only to owner/Admin. No location, contacts, microphone or camera permission is required by the app; file picker is user-selected.

Before submission, match Play Data Safety answers to the production backend, hosting, email provider and any future Firebase/gateway/SMS/NADRA service. Those services are not live in v4 code alone.
