# Deploying saranga.dev

Kestrel is the public edge — no nginx. TLS is terminated in-process when
`TLS_CERT` / `TLS_KEY` are set (HTTPS on :443, HTTP on :80 redirects).
Without them the app listens on `PORT` or `--port`, default 8080.

## Layout

```
Program.cs          endpoints (MapGet → Page.View → HTML)
Rendering/          ITemplateEngine, FluidTemplateEngine, ViewRenderer, ViewResult
Models/             Document, WritingListModel, PostModel, PageModel
Services/           ContentLibrary, Curated
Views/              .liquid templates, _layout wraps the view as {{ content | raw }}
static/             site.css, favicon, fonts
content/            pages/*.liquid, posts/*.liquid — Liquid body, <meta> front matter
archived/           previous implementations (not deployed)
```

No controllers. Every route returns a full HTML document.

Content is authored as Liquid. A content file is a run of `<meta name="…" content="…">`
tags (title, description, and for posts date / lede / minutes / summary), then a
Liquid body template. The meta tags are parsed away at startup; the body is
evaluated per request and injected into the layout.

## One-time server setup

Ubuntu 24.04, any VPS (Hetzner / DigitalOcean / Linode).

1. DNS A records: `@` and `www` → server IP.
2. Install the .NET 10 SDK.
3. Certbot for the certificates the app loads:

   ```sh
   certbot certonly --standalone -d saranga.dev -d www.saranga.dev
   ```

   Certs land in `/etc/letsencrypt/live/saranga.dev/`.
4. Create a `deploy` user and clone the repo to `/var/www/saranga`.
5. systemd unit `/etc/systemd/system/saranga.service`:

   ```ini
   [Unit]
   Description=saranga.dev
   After=network.target

   [Service]
   WorkingDirectory=/var/www/saranga
   ExecStart=/usr/bin/dotnet /var/www/saranga/publish/Saranga.dll
   Restart=always
   User=deploy
   Environment=TLS_CERT=/etc/letsencrypt/live/saranga.dev/fullchain.pem
   Environment=TLS_KEY=/etc/letsencrypt/live/saranga.dev/privkey.pem
   Environment=PORT=8080

   [Install]
   WantedBy=multi-user.target
   ```

6. `systemctl enable --now saranga`

## Shipping a change

```sh
git push
# on the server:
cd /var/www/saranga && git pull
dotnet publish -c Release -o publish
systemctl restart saranga
```

Restart is required: content and templates are loaded once at startup.

## Checklist after deploy

- [ ] `/` — hero, "Read the latest", writing list
- [ ] `/blog` — writing index
- [ ] `/blog/from-code-monkey-to-product-engineer` — post, date, read time
- [ ] `/about`, `/lrhof` — content pages
- [ ] `/nope` — styled 404
- [ ] `/static/site.css`, `/static/favicon.svg`, `/static/fonts/font.css` — 200
