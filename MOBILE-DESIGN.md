# AutoNexa v4 Mobile Design - White Golden Premium / Dark Luxury Showroom

Approved boards (Rafay, 23 Dec 2026): Design A light, Design B dark,
design-system board v1.2. Same layout/components in both themes.
Light is MAIN/default. Only Light/Dark - no System option.

## Logo (Golden Apex)
Geometric pillar "A": two strips + gold diamond on top + gold chevron.
Light theme: black strips (#111111). Dark theme: white strips (#FFFFFF).
Gold diamond/chevron #D4AF37 in both. Logo only on Login (no wordmark
text under it); small logo on Profile/Admin headers.

## Colour tokens (exact board palettes)
Design A White Golden: gold #D4AF37, pale gold tint #F3E5AB,
text #111111 / #2D2D2D family, page #F5F5F0, cards #FFFFFF.
Design B Dark Luxury: page #0D0E12, cards #1A1C23, gold #C5A059,
pale gold #E8D4A2, borders #3E4352, text #EAECEF.
Gold text on light uses deep gold #8A6D14 for contrast; bright gold is
the primary-button fill, always with dark text on it.
Semantic only: green = saving/success/verified/paid, yellow =
pending/warning/deadline, red = error/cancelled/refund danger.
Status chips: Verified/Confirmed green, Pending yellow, Cancelled red,
Best gold, Seats Left neutral.

## Components
- Boxed inputs (12dp radius, gold-tinted border), password eye icon
  inside the field (real image, never emoji), OTP = 6 boxes with
  auto-advance and paste-fill. Password rule stays 10+ characters.
- Gold primary buttons (54dp, 14dp radius), outline-gold secondary,
  red danger, grey disabled state, press scale feedback.
- Cards 18dp radius, soft shadow, big 16:9 car photo, heart overlay,
  market price struck through, group price one line in gold, saving
  green, gold progress bar with joined/slots row, spec chips.
- Bottom tabs for every role: Deals, Cars, Bookings, Alerts, Profile.
  Active tab gold, inactive grey. Admin/Dealer live inside Profile.
- Skeleton card loaders with shimmer, dashed-border empty states,
  pull-to-refresh in gold, gallery dots with gold selected dot,
  sticky bottom CTA on detail pages, symmetrical compare table.

## Motion + performance (low-end/mid-range Android first)
Opacity/transform only, 90-550ms, no layout animation:
button press scale 0.97, page fade/rise, card fade/slide on first load
only (recycled cells never re-animate), smooth collapsing header fade,
progress bars fill to real value, skeleton shimmer.
Reduced Motion toggle in Appearance turns all of it off.
CollectionViews stay virtualized with load-more; images use MAUI cache
with placeholder fallback. Large system fonts scale text; prices stay
one line. No fake numbers anywhere: every stat/price/count is real
backend data or an honest empty/loading state.
