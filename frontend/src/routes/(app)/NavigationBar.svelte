<script lang="ts">
  import { Calendar1, House, Share2 } from "@lucide/svelte";
  import mods_tgt_header from "#lib/assets/mods_tgt_header.png?enhanced";
  import { onMount, type Snippet } from "svelte";
  import AccountMenu from "./AccountMenu.svelte";
  import NavTab from "./NavTab.svelte";

  let { children }: { children: Snippet } = $props();

  import { resolve } from "$app/paths";
  import { session } from "#lib/auth/session.js";
  import {
    currentUserInformation,
    currentWorkingTimetable,
  } from "#lib/shared/shared.svelte.js";
  import type { NavigationItemProp } from "#lib/types/internal.js";
  import {
    PUBLIC_VERSION_NUMBER,
    PUBLIC_GITHUB_SHA_VALUE,
  } from "$app/env/public";

  // The server can't see what this browser has saved, and drawing it before the two agree mixes up the tabs
  let hydrated = $state(false);
  onMount(() => (hydrated = true));

  const navigation_items: NavigationItemProp[] = $derived([
    { icon: House, title: "Home", path: resolve("/(app)/home") },
    // The last timetable opened, so there's no tab until there has been one
    ...(hydrated && $currentWorkingTimetable.timetable_id
      ? [
          {
            icon: Calendar1,
            title: "Planner",
            path: resolve("/(app)/planner/[timetable_id]", {
              timetable_id: $currentWorkingTimetable.timetable_id,
            }),
            match: resolve("/(app)/planner"),
          },
        ]
      : []),
    {
      icon: Share2,
      title: "Shared with me",
      short: "Shared",
      path: resolve("/(app)/shared"),
    },
  ]);
</script>

<div class="flex min-h-screen flex-col">
  <header class="border-b-[1.5px] border-base-content/80 bg-base-200 px-4">
    <!-- One row on wide screens; on a phone the tabs drop to a row of their own -->
    <div class="container mx-auto flex items-end gap-x-8 max-md:flex-wrap">
      <a href={resolve("/(app)/home")} aria-label="Mods Together home">
        <enhanced:img
          class="aspect-5/2 h-14 w-auto"
          src={mods_tgt_header}
          alt=""
        />
      </a>
      <nav
        aria-label="Main"
        class="flex max-md:order-last max-md:w-full md:gap-1"
      >
        {#each navigation_items as item (item.title)}
          <NavTab {item} />
        {/each}
      </nav>
      <div class="ml-auto self-center">
        {#if hydrated && ($currentUserInformation.userId || $session === "signed-in")}
          <AccountMenu />
        {:else}
          <div class="my-1 size-10 skeleton rounded-full"></div>
        {/if}
      </div>
    </div>
  </header>

  <!-- Padded outside the container like the header and footer, so all three share their edges -->
  <div class="grow px-4">
    <main class="container mx-auto pt-4 md:pt-6">
      {@render children()}
    </main>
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
