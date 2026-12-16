<script lang="ts">
  import {
    Calendar1,
    Heart,
    House,
    Settings2,
    Share2,
    UserRound,
  } from "@lucide/svelte";
  import mods_tgt_header from "$lib/assets/mods_tgt_header.png?enhanced";
  import type { LayoutProps } from "../$types";
  import NavItemLargeScreen from "./NavItemLargeScreen.svelte";
  import UserAvatar from "./UserAvatar.svelte";

  // eslint-disable-next-line @typescript-eslint/no-unused-vars
  let { children }: LayoutProps = $props();

  import { resolve } from "$app/paths";
  import {
    currentUserInformation,
    currentWorkingTimetable,
  } from "$lib/shared/shared.svelte";
  import type { NavigationItemProp } from "$lib/types/internal";
  import {
    PUBLIC_VERSION_NUMBER,
    PUBLIC_GITHUB_SHA_VALUE,
  } from "$env/static/public";

  // There is no planner index page, so go back to the last timetable opened
  const planner_path = $derived(
    $currentWorkingTimetable.timetable_id
      ? `/planner/${$currentWorkingTimetable.timetable_id}`
      : "/home",
  );
  const navigation_items: NavigationItemProp[] = $derived([
    { icon: House, title: "Home", path: "/home" },
    {
      icon: Calendar1,
      title: "Planner",
      path: planner_path,
      match: "/planner",
    },
    { icon: Share2, title: "Shared with me", path: "/shared" },
    { icon: UserRound, title: "Profile", path: "/me" },
    { icon: Settings2, title: "Settings", path: "/settings" },
    { icon: Heart, title: "Support", path: "/support" },
  ]);
</script>

<div class="flex min-h-screen flex-col">
  <div class="grow-0 bg-base-200 px-2 shadow-sm md:px-0">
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
        class="flex w-full items-center justify-between px-2 pt-1 md:hidden"
      >
        {#each navigation_items as item}
          <NavItemLargeScreen information={item}></NavItemLargeScreen>
        {/each}
      </nav>
    </div>
  </div>

  <div class="container mx-auto grow px-2 md:px-0">
    <div class="flex w-full flex-col">
      <div class="flex grow">
        <nav
          aria-label="Main"
          class="mt-4 hidden w-4 flex-col gap-1 md:flex md:min-w-16 xl:min-w-48"
        >
          {#each navigation_items as item}
            <NavItemLargeScreen information={item}></NavItemLargeScreen>
          {/each}
        </nav>
        <main class="w-full min-w-0">
          {@render children()}
        </main>
      </div>
    </div>
  </div>

  <div class="bg-base-200">
    <footer class="container mx-auto grow-0 p-8 text-center">
      <div class="p-2">
        <a href={resolve("/(app)/report-issue")} class="link link-primary"
          >Report an Issue</a
        >
        •
        <a
          href="https://github.com/Tuxedolphin/mods-tgt"
          class="link link-primary"
          target="_blank"
          rel="noopener">Github</a
        >
        •
        <a href={resolve("/(app)/credits")} class="link link-primary"
          >Credits & Attributions</a
        >
      </div>
      <div>
        Module Data provided by the amazing team behind <a
          class="link link-primary"
          href="https://nusmods.com/"
          target="_blank"
          rel="noopener">NUSMods</a
        >
        through the
        <a
          href="https://api.nusmods.com/v2/"
          class="link link-primary"
          target="_blank"
          rel="noopener">NUSMods API</a
        >
      </div>
      <div>
        Built with much ❤️ by <a
          href="https://github.com/Tuxedolphin"
          class="link link-primary"
          target="_blank"
          rel="noopener">Zhuzhen</a
        >
        and
        <a
          href="https://github.com/Jyodann"
          class="link link-primary"
          target="_blank"
          rel="noopener">Jordan</a
        >
        for
        <a
          href="https://nusskylab-v2-dev.comp.nus.edu.sg/projects"
          class="link link-primary"
          target="_blank"
          rel="noopener">Orbital 2026</a
        >
      </div>

      <div>
        Copyright © 2026, Zhun • ModsTogether v{PUBLIC_VERSION_NUMBER}
        (<a
          class="link link-primary"
          target="_blank"
          rel="noopener"
          href="https://github.com/Tuxedolphin/mods-tgt/commit/{PUBLIC_GITHUB_SHA_VALUE}"
        >
          {PUBLIC_GITHUB_SHA_VALUE.slice(0, 7)}
        </a>)
      </div>
    </footer>
  </div>
</div>

<!-- Header -->
