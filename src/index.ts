/**
 * saranga.dev — a small server-rendered blog.
 *
 * Bun + Hono serve semantic HTML; HTMX (via hx-boost on <body>) turns
 * every link into an AJAX navigation while non-JS crawlers and users
 * still get full, linkable pages. That's the whole HATEOAS story:
 * links drive the application, the server just renders resources.
 */
import { Hono } from "hono";
import type { Context } from "hono";
import { resolve } from "node:path";
import { loadContent } from "./content";
import { redirects } from "./site";
import {
  blogIndexView,
  homeView,
  notFoundView,
  pageView,
  postView,
} from "./views";

const content = await loadContent(resolve(import.meta.dir, ".."));

const app = new Hono();

// ---------------------------------------------------------------------------
// Static assets (css / js / images)
// ---------------------------------------------------------------------------

const STATIC_ROOT = resolve("static");

async function serveFile(c: Context) {
  const rel = c.req.path.replace(/^\/+/, "");
  if (rel.includes("..") || rel.includes("\\")) return c.notFound();

  const filePath = resolve(STATIC_ROOT, rel);
  if (!filePath.startsWith(STATIC_ROOT)) return c.notFound(); // path traversal guard

  const file = Bun.file(filePath);
  if (!(await file.exists())) return c.notFound();

  return c.body(await file.arrayBuffer(), 200, {
    "Content-Type": file.type || "application/octet-stream",
    "Cache-Control": "public, max-age=3600",
  });
}

// ---------------------------------------------------------------------------
// Redirects
// ---------------------------------------------------------------------------

/** Redirect trailing slashes to the canonical (no-slash) path. */
app.use("*", async (c, next) => {
  const path = new URL(c.req.url).pathname;
  if (path.length > 1 && path.endsWith("/")) {
    return c.redirect(path.replace(/\/+$/, "") || "/", 308);
  }
  await next();
});

/** Legacy paths from the old blog must keep resolving. */
for (const [from, to] of Object.entries(redirects)) {
  app.get(from, (c) => c.redirect(to, 302));
}

// ---------------------------------------------------------------------------
// Pages
// ---------------------------------------------------------------------------

app.get("/", (c) => c.html(homeView(content.posts)));

app.get("/blog", (c) => c.html(blogIndexView(content.posts)));

app.get("/blog/:slug", (c) => {
  const post = content.postsBySlug.get(c.req.param("slug"));
  if (!post) return c.html(notFoundView(c.req.path), 404);
  c.header("Link", `<https://saranga.dev${post.canonicalUrl}>; rel="canonical"`);
  return c.html(postView(post));
});

/** Standalone content pages (e.g. /lrhof) live in content/pages/. */
app.get("/:slug{[a-z0-9-]+}", (c) => {
  const page = content.pagesBySlug.get(c.req.param("slug"));
  if (!page) return c.html(notFoundView(c.req.path), 404);
  c.header("Link", `<https://saranga.dev${c.req.path}>; rel="canonical"`);
  return c.html(pageView(page, c.req.path, page.slug));
});

// ---------------------------------------------------------------------------
// Static routes (registered after pages so pages win)
// ---------------------------------------------------------------------------

app.get("/css/*", serveFile);
app.get("/js/*", serveFile);
app.get("/img/*", serveFile);
app.get("/profile_pic.jpg", serveFile);
app.get("/favicon.ico", serveFile);
app.get("/apple-icon.png", serveFile);
app.get("/icon1.png", serveFile);

app.notFound((c) => c.html(notFoundView(c.req.path), 404));

export default {
  // macOS AirPlay Receiver occupies :5000, so we default to :8080.
  port: Number(process.env.PORT ?? 8080),
  fetch: app.fetch,
};
