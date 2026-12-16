import type { LucideIcon } from "@lucide/svelte";
export type NavigationItemProp = {
  icon: LucideIcon;
  title: string;
  path: string;
  /** Path prefix that marks the item as current; defaults to path. */
  match?: string;
};
