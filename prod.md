# Host saranga.dev — VPS + nginx + SSL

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
apt install -y nginx git make certbot python3-certbot-nginx ufw
ufw allow OpenSSH
ufw allow 'Nginx Full'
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

# build public/styles.css + public/**/*.html
# (make css concatenates css/ + components/*/*.css;
#  make html stitches components/layout/ + pages/ into public/)
make css html
```

Live tree:

```
/var/www/saranga.dev/
  public/          ← docroot (generated HTML + styles.css — do not hand-edit)
  pages/           ← page sources (title/description comments + <main> body)
  components/      ← SSI fragments + layout/ (internal only)
  css/
  bin/build-html   ← stitches layout + pages/ into public/
  nginx/           ← local-dev config only; production uses /etc/nginx
  Makefile
```

---

## 4. Production nginx site config

Create `/etc/nginx/sites-available/saranga.dev` (sudo). Production version of `nginx/nginx.conf`: same SSI + `internal` components, plus TLS and static headers.

```nginx
# /etc/nginx/sites-available/saranga.dev
server {
    listen 80;
    listen [::]:80;
    server_name saranga.dev www.saranga.dev;
    return 301 https://$host$request_uri;
}

server {
    listen 443 ssl;
    listen [::]:443 ssl;
    http2 on;

    server_name saranga.dev www.saranga.dev;

    # certbot will fill these in
    ssl_certificate     /etc/letsencrypt/live/saranga.dev/fullchain.pem;
    ssl_certificate_key /etc/letsencrypt/live/saranga.dev/privkey.pem;

    root /var/www/saranga.dev/public;
    index index.html;

    # SSI: <!--# include virtual="..." --> in processed HTML
    ssi on;

    location / {
        try_files $uri $uri.html $uri/index.html =404;
    }

    # Home is rewritten to /index.html by the index module — serve it, never redirect
    location = /index.html {
    }

    # /blog/index.html → /blog/
    location ~ ^(?<dir>.*/)?index\.html$ {
        return 301 $dir;
    }

    # Clean URLs: /about.html → /about
    location ~ ^(?<clean>.+)\.html$ {
        return 301 $clean;
    }

    # HTML fragments — SSI subrequests only, not browsable
    location ^~ /components/ {
        internal;
        alias /var/www/saranga.dev/components/;
    }

    location = /styles.css {
        add_header Cache-Control "public, max-age=3600";
    }
}
```

Enable it and drop the default site:

```bash
sudo ln -s /etc/nginx/sites-available/saranga.dev /etc/nginx/sites-enabled/
sudo rm -f /etc/nginx/sites-enabled/default
sudo nginx -t
```

**TLS certs don't exist yet**, so either comment out the `ssl_certificate*` lines for the first `nginx -t`, or get certs first (next step) then uncomment. Easiest order:

1. Temporarily use only the `:80` server block (no `ssl` yet).
2. Run certbot (step 5) — it edits the config and installs certs.
3. Confirm HTTPS works.

---

## 5. SSL with Let's Encrypt (certbot)

With DNS pointed at the box and nginx loading the site on :80:

```bash
sudo certbot --nginx -d saranga.dev -d www.saranga.dev
```

Certbot will:
- prove domain control
- install certs
- rewrite your site config for HTTPS (your `return 301 https://...` + ssl listeners)

Auto-renew is already scheduled. Verify:

```bash
sudo certbot renew --dry-run
```

---

## 6. Test

```bash
sudo nginx -t && sudo systemctl reload nginx

curl -I https://saranga.dev
curl -s https://saranga.dev | head
# header/footer must be inlined (SSI working):
curl -s https://saranga.dev | grep -E 'header|footer'

# components must NOT be browsable:
curl -I https://saranga.dev/components/header/header.html   # expect 404
```

Also open `https://saranga.dev` in a browser. You should see the page with header + footer.

---

## 7. Day-to-day deploy (updating content)

From your Mac:

```bash
# edit files, commit, push to GitHub
git push origin main

# on the server
ssh deploy@203.0.113.10
cd /var/www/saranga.dev
git pull
make css html
sudo systemctl reload nginx   # only needed if you change nginx config
```

If you edit only pages/, layout, header/footer, or CSS (not `nginx.conf`), `git pull && make css html` is enough — nginx serves the new files immediately. Edit `pages/` + `components/layout/`, never the generated `public/*.html`.

---

## Checklist

| Step | Check |
|------|--------|
| DNS A records | `dig saranga.dev +short` = VPS IP |
| Files | `/var/www/saranga.dev` cloned, `make css html` run |
| nginx | `sites-available/saranga.dev` enabled, `nginx -t` clean |
| SSL | certbot succeeded, `https://saranga.dev` loads |
| SSI | page source shows header/footer inlined |
| Internal | `/components/...` returns 404 publicly |
| Renewal | `certbot renew --dry-run` OK |

---

## Decisions

- **www vs apex** — config above serves both. To force apex-only, add `return 301 https://saranga.dev$request_uri;` on the www server block.
- **Firewall** — `Nginx Full` is fine; can tighten to 22/80/443 only.
