import type { LucideIcon } from "@lucide/svelte";
export type NavigationItemProp = {
  icon: LucideIcon;
  title: string;
  /** A shorter title for the phone tab bar. */
  short?: string;
  path: string;
  /** Path prefix that marks the item as current; defaults to path. */
  match?: string;
};
