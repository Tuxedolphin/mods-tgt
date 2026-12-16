/**
 * The in-app path to return to after logging in, or undefined if `next` could lead off the site
 * ("//evil.example", "/\evil.example", "https://…") or back to the login page.
 */
export function safeReturnPath(next: string | null): string | undefined {
  if (!next || !next.startsWith("/") || /^\/[/\\]/.test(next)) return undefined;
  const url = new URL(next, "https://mods-tgt.invalid");
  if (url.origin !== "https://mods-tgt.invalid") return undefined;
  if (url.pathname === "/login") return undefined;
  return url.pathname + url.search;
}
