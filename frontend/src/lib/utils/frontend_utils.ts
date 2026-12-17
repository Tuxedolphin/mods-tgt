import type { RoomRole, RoomVisibility } from "$lib/types/db_raw_types";

/** Themes offered in Settings. Valentine is left out because its text fails WCAG AA contrast. */
export const daisy_ui_themes = [
  "modstgt",
  "modstgt-night",
  "light",
  "dark",
  "cupcake",
  "bumblebee",
  "emerald",
  "corporate",
  "synthwave",
  "retro",
  "cyberpunk",
  "halloween",
  "garden",
  "forest",
  "aqua",
  "lofi",
  "pastel",
  "fantasy",
  "wireframe",
  "black",
  "luxury",
  "dracula",
  "cmyk",
  "autumn",
  "business",
  "acid",
  "lemonade",
  "night",
  "coffee",
  "winter",
  "dim",
  "nord",
  "sunset",
  "caramellatte",
  "abyss",
  "silk",
];

export function sleep(ms: number) {
  return new Promise((resolve) => setTimeout(resolve, ms));
}

export function get_room_visibility_description(role: RoomVisibility): string {
  switch (role) {
    case "publicEdit":
      return "Anyone with the link and a Mods Together account can join and edit.";
    case "publicView":
      return "Anyone with the link and a Mods Together account can view.";
    case "restricted":
      return "Only the people above can open it.";
  }

  return "Invalid";
}

export function format_room_visibility_to_string(role: RoomVisibility): string {
  switch (role) {
    case "publicEdit":
      return "Anyone with the link can edit";
    case "publicView":
      return "Anyone with the link can view";
    case "restricted":
      return "Restricted";
  }

  return "Invalid";
}

export function format_room_role_to_string(role: RoomRole): string {
  switch (role) {
    case "editor":
      return "Editor";
    case "owner":
      return "Owner";
    case "viewer":
      return "Viewer";
  }

  return "Invalid";
}
