/**
 * Content loading: each post/page is a Markdown file with a small
 * frontmatter block at the top.
 *
 *   ---
 *   title: Some title
 *   publishedAt: 2024-02-29
 *   summary: One-line description.
 *   ---
 *   Markdown body...
 *
 * Everything is parsed once at startup and kept in memory.
 */
import { readdir, readFile } from "node:fs/promises";
import { join } from "node:path";
import { marked } from "marked";

export interface Post {
  slug: string;
  title: string;
  summary: string;
  publishedAt: string; // YYYY-MM-DD
  image?: string;
  bodyHtml: string;
  canonicalUrl: string;
}

export interface Page {
  slug: string;
  title: string;
  summary: string;
  bodyHtml: string;
}

export interface Content {
  /** Posts newest-first. */
  posts: Post[];
  postsBySlug: Map<string, Post>;
  pagesBySlug: Map<string, Page>;
}

/** A parsed file: validated frontmatter + rendered Markdown body. */
interface LoadedDoc {
  slug: string;
  title: string;
  summary: string;
  publishedAt?: string;
  image?: string;
  bodyHtml: string;
}

/** Split a file into its frontmatter data and Markdown body. */
function parseFrontmatter(src: string): { data: Record<string, string>; body: string } {
  const match = /^---\r?\n([\s\S]*?)\r?\n---\r?\n?([\s\S]*)$/.exec(src);
  if (!match || match[1] === undefined || match[2] === undefined) {
    return { data: {}, body: src };
  }

  const data: Record<string, string> = {};
  for (const line of match[1].split(/\r?\n/)) {
    const sep = line.indexOf(":");
    if (sep === -1) continue;
    const key = line.slice(0, sep).trim();
    const value = line
      .slice(sep + 1)
      .trim()
      .replace(/^['"](.*)['"]$/, "$1"); // strip surrounding quotes
    data[key] = value;
  }
  return { data, body: match[2] };
}

/** Load, validate, and render every .md file in a directory. */
async function loadDir(dir: string): Promise<LoadedDoc[]> {
  const entries = await readdir(dir, { withFileTypes: true });
  const out: LoadedDoc[] = [];

  for (const entry of entries) {
    if (!entry.isFile() || !entry.name.endsWith(".md")) continue;

    const slug = entry.name.replace(/\.md$/, "");
    const raw = await readFile(join(dir, entry.name), "utf8");
    const { data, body } = parseFrontmatter(raw);

    const { title, summary, publishedAt, image } = data;
    if (!title) throw new Error(`${dir}/${entry.name}: missing "title" in frontmatter`);
    if (!summary) throw new Error(`${dir}/${entry.name}: missing "summary" in frontmatter`);

    out.push({
      slug,
      title,
      summary,
      publishedAt,
      image,
      bodyHtml: await marked.parse(body),
    });
  }
  return out;
}

/** Load all posts and pages. Throws with the offending file on bad input. */
export async function loadContent(root: string): Promise<Content> {
  const postsBySlug = new Map<string, Post>();
  const pagesBySlug = new Map<string, Page>();

  for (const doc of await loadDir(join(root, "content/posts"))) {
    if (!doc.publishedAt) {
      throw new Error(`content/posts/${doc.slug}.md: missing "publishedAt" in frontmatter`);
    }
    postsBySlug.set(doc.slug, {
      slug: doc.slug,
      title: doc.title,
      summary: doc.summary,
      publishedAt: doc.publishedAt,
      image: doc.image,
      bodyHtml: doc.bodyHtml,
      canonicalUrl: `/blog/${doc.slug}`,
    });
  }

  for (const doc of await loadDir(join(root, "content/pages"))) {
    pagesBySlug.set(doc.slug, {
      slug: doc.slug,
      title: doc.title,
      summary: doc.summary,
      bodyHtml: doc.bodyHtml,
    });
  }

  const posts = [...postsBySlug.values()].sort((a, b) => {
    if (a.publishedAt === b.publishedAt) return a.slug < b.slug ? -1 : 1;
    return a.publishedAt < b.publishedAt ? 1 : -1; // newest first
  });

  return { posts, postsBySlug, pagesBySlug };
}
