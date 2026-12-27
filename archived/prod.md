# Host saranga.dev — VPS + Kestrel + TLS

No nginx. The site is a C# application server: **Kestrel + Fluid (Liquid)**.
No Razor, no .cshtml, no ASP.NET Core MVC.

Assumes Ubuntu 24.04 (Hetzner/DigitalOcean/Linode). Adapt package manager if not.

---

## 1. Get a VPS and point DNS at it

1. Create a small VPS (1 vCPU / 1–2 GB is plenty). Note its **public IP** (e.g. `203.0.113.10`).
2. At your domain registrar for **saranga.dev**, add:

| Type | Name | Value |
|------|------|-------|
| A    | `@`  | `203.0.113.10` |
| A    | `www`| `203.0.113.10` |

3. Wait for DNS to resolve (`dig saranga.dev +short` → your IP). Certbot needs this.

---

## 2. Harden the server (basics)

```bash
ssh root@203.0.113.10

adduser deploy
usermod -aG sudo deploy
# copy your SSH key for deploy, then lock root:
# (from your Mac) ssh-copy-id deploy@203.0.113.10
# on the server:
passwd -l root   # optional but recommended after key login works

apt update && apt upgrade -y
apt install -y git make dotnet-sdk-10.0 certbot ufw
ufw allow OpenSSH
ufw allow 80
ufw allow 443
ufw enable
```

Then work as `deploy` (not root):

```bash
ssh deploy@203.0.113.10
```

---

## 3. Put the site on the server

```bash
sudo mkdir -p /var/www/saranga.dev
sudo chown deploy:deploy /var/www/saranga.dev
git clone https://github.com/bsaranga/saranga.dev.git /var/www/saranga.dev
cd /var/www/saranga.dev

# generate public/styles.css and build the server
make css build
```

Live tree:

```
/var/www/saranga.dev/
  src/Blog/        ← Kestrel app (Program, Site, controllers, templates engine)
  templates/       ← Liquid templates (layout, partials, pages)
  content/         ← front-matter documents (pages/ + posts/)
  public/          ← static assets (fonts, favicon, generated styles.css)
  css/             ← stylesheet sources (make css concatenates them)
  Makefile
```

---

## 4. TLS certificates (Let's Encrypt, no nginx)

Stop nothing — there is no web server yet. Get certs with the standalone authenticator
*before* the app binds :443, or use `--webroot` once Kestrel is up on :80.

Easiest first boot:

```bash
sudo certbot certonly --standalone \
  -d saranga.dev -d www.saranga.dev \
  --email you@example.com --agree-tos -n
```

Certs land in `/etc/letsencrypt/live/saranga.dev/`. Auto-renewal is scheduled by certbot.
Because standalone needs port 80 free, either run certbot before the app, or switch to
webroot later:

```bash
sudo certbot certonly --webroot -w /var/www/saranga.dev/public \
  -d saranga.dev -d www.saranga.dev
```

(The app does not serve `/.well-known` yet — if you go the webroot route, add a
static passthrough for `.well-known/acme-challenge/` first, or keep using standalone
during renewals with the app stopped.)

---

## 5. systemd unit

Create `/etc/systemd/system/saranga.service` (sudo):

```ini
[Unit]
Description=saranga.dev (Kestrel + Fluid)
After=network.target

[Service]
Type=notify
User=deploy
WorkingDirectory=/var/www/saranga.dev
ExecStart=/var/www/saranga.dev/publish/Saranga
Restart=always
RestartSec=3
Environment=ASPNETCORE_ENVIRONMENT=Production
Environment=PORT=8080

# TLS at the app edge — Kestrel terminates HTTPS itself.
Environment=TLS_CERT=/etc/letsencrypt/live/saranga.dev/fullchain.pem
Environment=TLS_KEY=/etc/letsencrypt/live/saranga.dev/privkey.pem

[Install]
WantedBy=multi-user.target
```

Publish the app, then start:

```bash
cd /var/www/saranga.dev
dotnet publish src/Blog/Blog.csproj -c Release -o publish
sudo systemctl daemon-reload
sudo systemctl enable --now saranga
sudo systemctl status saranga
```

The process listens on **:8080** (HTTP) in local/dev. When `TLS_CERT` and `TLS_KEY` are
set (as in the unit above), Kestrel binds **:443** with those certs and **:80** only to
redirect to HTTPS. `Site` 301s `www.` → apex and plain HTTP → HTTPS (except loopback).

---

## 6. Test

```bash
curl -I http://127.0.0.1:8080
curl -s http://127.0.0.1:8080 | head
# header/footer must be inlined (Liquid partials):
curl -s http://127.0.0.1:8080 | grep -E 'site-header|site-footer'

# clean URLs + redirects
curl -I http://127.0.0.1:8080/about.html          # 301 → /about
curl -I http://127.0.0.1:8080/blog/index.html     # 301 → /blog/

# static
curl -I http://127.0.0.1:8080/styles.css
curl -I http://127.0.0.1:8080/fonts/font.css
curl -I http://127.0.0.1:8080/favicon.svg

# 404 page
curl -s http://127.0.0.1:8080/nope | grep -i 'not found'
```

---

## 7. Day-to-day deploy (updating content)

From your Mac:

```bash
# edit templates/, content/, css/ — commit, push
git push origin main

# on the server
ssh deploy@203.0.113.10
cd /var/www/saranga.dev
git pull
make css
dotnet publish src/Blog/Blog.csproj -c Release -o publish
sudo systemctl restart saranga
```

Content-only changes (`content/**`) and template changes (`templates/**`) still need a
restart so the startup cache reloads — the library is loaded once at boot.

---

## Checklist

| Step | Check |
|------|--------|
| DNS A records | `dig saranga.dev +short` = VPS IP |
| Files | repo cloned, `make css build` clean |
| Certs | `certbot certonly` succeeded |
| systemd | `systemctl status saranga` active |
| Pages | `/`, `/blog`, `/about`, `/lrhof`, a post — 200 |
| Redirects | `/about.html` → `/about` (301) |
| Static | `/styles.css`, `/fonts/font.css`, `/favicon.svg` — 200 |
| 404 | `/nope` renders the not-found page |
| Renewal | `certbot renew --dry-run` OK |

---

## Decisions

- **www vs apex** — the app 301s `www.` → apex. To serve both, drop that check in `Site.HandleAsync`.
- **Firewall** — 22/80/443 is enough once TLS is on 443.
- **No reverse proxy** — Kestrel is the public edge. Add Caddy/nginx only if you want
  automatic ACME or multi-site routing; nothing in the app requires it.
