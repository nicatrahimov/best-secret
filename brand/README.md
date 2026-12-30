# Best Secret logo

`preview.png` shows everything on one page. The SVG files are the masters: they stay sharp at any size. Everything else is exported from them.

| Need | File |
|---|---|
| Logo with tagline | `svg/logo-gold.svg` |
| One-line logo (site header, signature) | `svg/logo-horizontal-gold.svg` |
| Rose and S only | `svg/mark-gold.svg` |
| Name only | `svg/wordmark-gold.svg` |
| Word, Instagram and other apps that do not take SVG | `png/` (transparent background) |
| Profile picture (Instagram, WhatsApp, Telegram) | `png/avatar-cream.png`, `png/avatar-dark.png` |
| Link preview image | `png/social-1200x630.png` |
| Printing: boxes, bags, business cards | `logo-print.pdf` (vector, flat gold) |
| Browser and phone icons | `icons/` |

Each logo comes in three colours: `gold` for light backgrounds, `white` for dark ones and `dark` for one-colour printing.
The one-line logo has a slightly bolder rose, so it stays readable when small. Below about 150 px use `mark`.

Colours: gold `#a67f3b` (gradient `#94702f` to `#c9a259`), ink `#211c18`, dark green `#25291e`, cream `#fbf8f3`.

`original/best-secret.jpeg` is the first raster logo that these files were redrawn from.

The site uses copies in `frontend/public/brand` and the icons in `frontend/public`. Browsers keep them for a year, so give
a changed file a new name and update its references.
