/**
 * Page templates using Hono's html`` tagged templates — plain strings
 * with ${} interpolation (auto-escaped). Trusted HTML (our own rendered
 * Markdown, JSON-LD) is passed through with raw().
 */
import { html, raw } from "hono/html";
import type { HtmlEscapedString } from "hono/utils/html";
import type { Post } from "./content";
import {
  baseUrl,
  description as siteDescription,
  footerLinks,
  lang,
  nav,
  pageTitle,
  siteName,
} from "./site";

/** What the html`` tagged template produces. */
type Fragment = HtmlEscapedString | Promise<HtmlEscapedString>;

export interface ViewOptions {
  title: string;
  description?: string;
  canonicalPath: string;
  navCurrent?: string;
  headExtra?: string;
  content: Fragment;
}

/** Full HTML page. hx-boost turns every link into an AJAX navigation. */
export function layout(opts: ViewOptions) {
  const canonical = baseUrl + opts.canonicalPath;
  return html`<!DOCTYPE html>
<html lang="${lang}">
<head>
  <meta charset="utf-8">
  <meta name="viewport" content="width=device-width, initial-scale=1">
  <title>${pageTitle(opts.title)}</title>
  <meta name="description" content="${opts.description ?? siteDescription}">
  <link rel="canonical" href="${canonical}">
  <link rel="stylesheet" href="/css/site.css">
  <link rel="icon" href="/favicon.ico" sizes="any">
  <link rel="apple-touch-icon" href="/apple-icon.png">
  ${opts.headExtra ? raw(opts.headExtra) : ""}
</head>
<body hx-boost="true">
  <div class="shell">
    ${navView(opts.navCurrent)}
    <main id="content" class="content">
      ${opts.content}
    </main>
    ${footerView()}
  </div>
  <script src="/js/htmx.min.js"></script>
  <script type="module" src="/js/relative-time.js"></script>
</body>
</html>`;
}

function navView(current?: string) {
  return html`<nav class="site-nav" aria-label="Site">
    <ul>
      ${nav.map(
        (item) =>
          html`<li>
            <a href="${item.href}"${item.key === current ? raw(' aria-current="page"') : ""}>${item.text}</a>
          </li>`,
      )}
    </ul>
  </nav>`;
}

function footerView() {
  return html`<footer class="site-footer">
    <ul class="identity">
      ${footerLinks.map(
        (link) =>
          html`<li>
            <a href="${link.href}" rel="me noopener noreferrer" target="_blank">${link.text}</a>
          </li>`,
      )}
    </ul>
    <p class="colophon">© ${new Date().getFullYear()} MIT Licensed</p>
  </footer>`;
}

/** Shared post list (home + blog index). */
function postListView(posts: Post[]) {
  if (posts.length === 0) return html`<p class="empty">No posts yet.</p>`;
  return html`<ul class="post-list">
    ${posts.map(
      (post) => html`<li>
        <relative-time datetime="${post.publishedAt}">${formatDate(post.publishedAt)}</relative-time>
        <a href="/blog/${post.slug}">${post.title}</a>
        <p class="summary">${post.summary}</p>
      </li>`,
    )}
  </ul>`;
}

export function homeView(posts: Post[]) {
  return layout({
    title: "",
    canonicalPath: "/",
    navCurrent: "home",
    content: html`<section>
      <h1 class="page-title">Hello! This is saranga.dev</h1>
      <div class="bio">
        <img class="profile" src="/profile_pic.jpg" alt="Author Image" width="150" height="150">
        <p>👋 Hey, I'm Saranga, a full-stack developer with a strong command of the Microsoft ecosystem, especially .NET Core and C#. I'm language-agnostic at heart and comfortable working across various languages, tools, and environments, I've got experience in Python, JavaScript, TypeScript, C, Rust, and Unix-based environments. What matters to me most is writing clean, reliable, and maintainable code. I approach software engineering with a deep respect for fundamentals: data-structures, algorithms, memory management, clean architecture, separation of concerns, and test-driven development, applied pragmatically, not dogmatically. Over the past few years, I've worked across several technology stacks. I've refactored legacy codebases, built distributed systems, automated testing and deployment pipelines, and strengthened codebases with scalable patterns and meaningful tests. My goal isn't just to get things working, it's to make sure they stay working, with clarity and confidence.</p>
        <p>This blog is where I share what I learn; be it deep dives into .NET or system design, or thoughts on clean code I believe that sharing knowledge is a powerful way to reinforce my own understanding and help others in the community. You can check my curated learning resources <a href="/lrhof">here at LRHOF.</a></p>
      </div>
      <div class="post-index">
        <h2 class="section-title">Writing</h2>
        ${postListView(posts)}
      </div>
    </section>`,
  });
}

export function blogIndexView(posts: Post[]) {
  return layout({
    title: "Blog",
    description: "Welcome to my blog.",
    canonicalPath: "/blog",
    navCurrent: "blog",
    content: html`<section>
      <h1 class="page-title">My Blog</h1>
      ${postListView(posts)}
    </section>`,
  });
}

export function postView(post: Post) {
  return layout({
    title: post.title,
    description: post.summary,
    canonicalPath: post.canonicalUrl,
    navCurrent: "blog",
    headExtra: jsonLdBlogPosting(post),
    content: html`<article>
      <h1 class="page-title">${post.title}</h1>
      <p class="byline">
        <relative-time datetime="${post.publishedAt}">${formatDate(post.publishedAt)}</relative-time>
      </p>
      ${raw(post.bodyHtml)}
    </article>`,
  });
}

export function pageView(page: { title: string; summary: string; bodyHtml: string }, path: string, navKey: string) {
  return layout({
    title: page.title,
    description: page.summary,
    canonicalPath: path,
    navCurrent: navKey,
    content: html`<article>
      <h1 class="page-title">${page.title}</h1>
      ${raw(page.bodyHtml)}
    </article>`,
  });
}

export function notFoundView(requestPath: string) {
  return layout({
    title: "Page Not Found",
    description: "The requested page could not be found.",
    canonicalPath: requestPath,
    content: html`<section class="not-found">
      <h1 class="page-title">404 — Page Not Found</h1>
      <p>Nothing lives at <code>${requestPath}</code>. It may have moved, or never existed.</p>
      <p>Try the <a href="/">home page</a> or the <a href="/blog">blog index</a>.</p>
    </section>`,
  });
}

/** JSON-LD BlogPosting for a post (semantic web / rich results). */
function jsonLdBlogPosting(post: Post): string {
  const payload: Record<string, unknown> = {
    "@context": "https://schema.org",
    "@type": "BlogPosting",
    headline: post.title,
    description: post.summary,
    datePublished: post.publishedAt,
    url: baseUrl + post.canonicalUrl,
    mainEntityOfPage: baseUrl + post.canonicalUrl,
    author: { "@type": "Person", name: "Saranga B", url: baseUrl },
    publisher: { "@type": "Organization", name: siteName, url: baseUrl },
  };
  if (post.image) payload.image = baseUrl + post.image;

  // Escape "<" so the JSON cannot break out of the script element.
  const json = JSON.stringify(payload).replace(/</g, "\\u003c");
  return `<script type="application/ld+json">${json}</script>`;
}

function formatDate(iso: string): string {
  return new Date(iso + "T00:00:00Z").toLocaleDateString("en-US", {
    year: "numeric",
    month: "long",
    day: "numeric",
    timeZone: "UTC",
  });
}
