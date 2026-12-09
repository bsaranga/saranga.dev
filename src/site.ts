/**
 * Site-wide identity and link targets. Everything that identifies the
 * site lives here — the rest of the code just reads it.
 */

export const baseUrl = "https://saranga.dev";
export const lang = "en";
export const siteName = "Saranga Dot Dev";

export const defaultTitle = "Saranga B | Site";
/** %s is replaced with the page title. */
export const titleTemplate = "%s | @ saranga.dev";

export const description =
  "Full-stack .NET specialist passionate about crafting reliable, " +
  "maintainable software. I thrive on modernizing legacy systems, driving clean " +
  "code and TDD, and building scalable solutions that last. Problem solver at " +
  "heart, focused on delivering high-quality, future-ready software.";

/** Primary navigation. These hrefs are the site's hypermedia affordances. */
export const nav = [
  { href: "/", text: "home", key: "home" },
  { href: "/blog", text: "blog", key: "blog" },
  { href: "/lrhof", text: "lrhof", key: "lrhof" },
];

/** Identity links rendered with rel="me" in the footer. */
export const footerLinks = [
  { href: "https://github.com/bsaranga", text: "github.com/bsaranga" },
  { href: "https://github.com/bsaranga/saranga.dev", text: "source" },
];

/** Legacy paths that must keep working (inbound links from the old blog). */
export const redirects: Record<string, string> = {
  "/from-code-monkey-to-product-engineer-the-evolution-of-software-engineering-in-the-age-of-llms-3c79a508464d":
    "/blog/codemonkey",
};

export function pageTitle(title: string): string {
  return title ? titleTemplate.replace("%s", title) : defaultTitle;
}
