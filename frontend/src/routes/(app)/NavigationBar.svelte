<script lang="ts">
  import {
    Calendar1,
    House,
    Settings2,
    Share2,
    UserRound,
  } from "@lucide/svelte";
  import mods_tgt_header from "#lib/assets/mods_tgt_header.png?enhanced";
  import type { Snippet } from "svelte";
  import NavItemLargeScreen from "./NavItemLargeScreen.svelte";
  import UserAvatar from "./UserAvatar.svelte";

  let { children }: { children: Snippet } = $props();

  import { resolve } from "$app/paths";
  import {
    currentUserInformation,
    currentWorkingTimetable,
  } from "#lib/shared/shared.svelte.js";
  import type { NavigationItemProp } from "#lib/types/internal.js";
  import {
    PUBLIC_VERSION_NUMBER,
    PUBLIC_GITHUB_SHA_VALUE,
  } from "$app/env/public";

  // There is no planner index page, so go back to the last timetable opened
  const planner_path = $derived(
    $currentWorkingTimetable.timetable_id
      ? resolve("/(app)/planner/[timetable_id]", {
          timetable_id: $currentWorkingTimetable.timetable_id,
        })
      : resolve("/(app)/home"),
  );
  const navigation_items: NavigationItemProp[] = $derived([
    { icon: House, title: "Home", path: resolve("/(app)/home") },
    {
      icon: Calendar1,
      title: "Planner",
      path: planner_path,
      match: resolve("/(app)/planner"),
    },
    {
      icon: Share2,
      title: "Shared with me",
      short: "Shared",
      path: resolve("/(app)/shared"),
    },
    { icon: UserRound, title: "Profile", path: resolve("/(app)/me") },
    { icon: Settings2, title: "Settings", path: resolve("/(app)/settings") },
  ]);
</script>

<div class="flex min-h-screen flex-col">
  <div class="grow-0 bg-base-200 px-4 shadow-sm">
    <div class="container mx-auto flex justify-between">
      <div class="flex items-center">
        <a href={resolve("/(app)/home")} aria-label="Mods Together home">
          <enhanced:img
            class="aspect-5/2 h-14 w-auto align-middle"
            src={mods_tgt_header}
            alt=""
          />
        </a>
      </div>

      <div class="flex items-center gap-1">
        <p class="hidden sm:block">@{$currentUserInformation.handle}</p>
        <UserAvatar></UserAvatar>
      </div>
    </div>

    <div>
      <nav
        aria-label="Main"
        class="flex w-full items-center justify-between pt-1 md:hidden"
      >
        {#each navigation_items as item (item.title)}
          <NavItemLargeScreen information={item}></NavItemLargeScreen>
        {/each}
      </nav>
    </div>
  </div>

  <!-- Padded outside the container like the header and footer, so all three share their edges -->
  <div class="grow px-4">
    <div class="container mx-auto">
      <div class="flex md:gap-4 lg:gap-8">
        <nav
          aria-label="Main"
          class="mt-5 hidden shrink-0 flex-col gap-1 md:flex md:w-16 lg:w-48"
        >
          {#each navigation_items as item (item.title)}
            <NavItemLargeScreen information={item}></NavItemLargeScreen>
          {/each}
        </nav>
        <main class="w-full min-w-0 pt-4 md:pt-6">
          {@render children()}
        </main>
      </div>
    </div>
  </div>

  <footer class="mt-12 bg-base-200 px-4 py-4 text-sm">
    <div
      class="container mx-auto flex flex-wrap items-center justify-center gap-x-5 gap-y-1 text-center md:justify-between"
    >
      <p>
        Class data from <a
          class="font-medium link-hover"
          href="https://nusmods.com/"
          target="_blank"
          rel="noopener">NUSMods</a
        >. Made with ❤️ by Zhuzhen and Jordan for Orbital 2026.
      </p>
      <ul class="flex flex-wrap justify-center gap-x-4 *:py-1">
        <li>
          <a href={resolve("/(app)/support")} class="link-hover">Support us</a>
        </li>
        <li>
          <a href={resolve("/(app)/report-issue")} class="link-hover"
            >Report an issue</a
          >
        </li>
        <li>
          <a href={resolve("/(app)/credits")} class="link-hover">Credits</a>
        </li>
        <li>
          <a
            href="https://github.com/Tuxedolphin/mods-tgt"
            class="link-hover"
            target="_blank"
            rel="noopener">GitHub</a
          >
        </li>
        <li>
          <a
            class="link-hover"
            target="_blank"
            rel="noopener"
            href="https://github.com/Tuxedolphin/mods-tgt/commit/{PUBLIC_GITHUB_SHA_VALUE}"
            title="Version {PUBLIC_VERSION_NUMBER}, {PUBLIC_GITHUB_SHA_VALUE.slice(
              0,
              7,
            )}">v{PUBLIC_VERSION_NUMBER}</a
          >
        </li>
      </ul>
    </div>
  </footer>
</div>
