/**
 * The in-app path to return to after logging in, or undefined if `next` could lead off the site
 * ("//evil.example", "/\evil.example", "https://…") or back to a page that is itself
 * part of getting in.
 */
export function safeReturnPath(next: string | null): string | undefined {
  if (!next || !next.startsWith("/") || /^\/[/\\]/.test(next)) return undefined;
  const url = new URL(next, "https://mods-tgt.invalid");
  if (url.origin !== "https://mods-tgt.invalid") return undefined;
  if (["/login", "/welcome"].includes(url.pathname)) return undefined;
  return url.pathname + url.search;
}

const STORAGE_KEY = "returnPath";
const KEPT_FOR_MS = 24 * 60 * 60 * 1000;

/**
 * Keeps where someone was headed while they sign up, which takes them out to their email and back
 * through the login and welcome pages.
 */
export function rememberReturnPath(next: string | null) {
  const path = safeReturnPath(next);
  if (!path) return;
  localStorage.setItem(STORAGE_KEY, JSON.stringify({ path, at: Date.now() }));
}

export const forgetReturnPath = () => localStorage.removeItem(STORAGE_KEY);

/** Where they were headed, once. */
export function takeReturnPath(): string | undefined {
  const stored = localStorage.getItem(STORAGE_KEY);
  forgetReturnPath();
  try {
    const { path, at } = JSON.parse(stored ?? "{}");
    return Date.now() - at < KEPT_FOR_MS ? safeReturnPath(path) : undefined;
  } catch {
    return undefined;
  }
}
