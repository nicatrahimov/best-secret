# Best Secret storefront

Use Node 24.15 or newer within the Node 24 release line. Start the Development API on port 5080 using the repository instructions. From this directory run:

```sh
npm ci
npm start
```

Open http://localhost:4200 or http://localhost:4200/en. The development server proxies public API requests to the local backend. To verify the application:

```sh
npm run lint
npm run format:check
npm test -- --watch=false
npm run build
```

Open http://localhost:4200/admin for the admin panel. Use the account seeded by the Development API. The API sets the session cookie on the same origin through the development proxy. The admin language is remembered in the browser.

The production SSR process defaults to port 4000. Configure `SITE_URL` for canonical links and `API_INTERNAL_URL` for the server's API origin. On deployment, the same public host routes `/api/*`, `/sitemap.xml` and `/robots.txt` to the API and serves uploaded `/images/*` through the reverse proxy. The built-in homepage images are served by Angular. Run the built SSR process with `npm run serve:ssr:best-secret`.

The production build accepts `bestsecret.az`, `localhost` and `127.0.0.1`. Set `NG_ALLOWED_HOSTS` to the comma-separated hostnames for additional environments, such as `preview.bestsecret.az`.

The homepage shows the first active banner from the API. Without a banner it uses the built-in `public/atelier/hero.webp`; categories without an image use the artwork in `public/atelier/cats.webp`. Cormorant Garamond, Jost and Noto Sans are served locally; Noto Sans is the homepage body font and supplies the Azerbaijani letters Ə and ə elsewhere. Font licenses ship under `/licenses/`.

When running `ng serve`, the development proxy forwards `/images/**` to the local API on port 5080. The API serves the generated WebP sizes from its configured storage path in Development, so no separate frontend environment variable is necessary. Production media is served by Caddy. The storefront shows a placeholder for products without photographs.

The cart stores variant IDs and quantities in `bestsecret.cart.v1`. Opening the drawer and selecting checkout both fetch a live API quote. Changed prices or availability are shown before the shopper confirms again. WhatsApp receives the currently available lines and API totals from the confirmed quote.
