<script lang="ts">
  import { LogOut, Settings2, UserRound } from "@lucide/svelte";
  import { resolve } from "$app/paths";
  import { page } from "$app/state";
  import UserAvatarComponent from "#lib/components/Profile/UserAvatarComponent.svelte";
  import {
    currentUserInformation,
    sendToLogin,
  } from "#lib/shared/shared.svelte.js";
  import { logout_db } from "#lib/utils/db_operations.js";

  const id = $props.id();
  const LINKS = [
    { icon: UserRound, title: "Profile", path: resolve("/(app)/me") },
    { icon: Settings2, title: "Settings", path: resolve("/(app)/settings") },
  ];
  const isCurrent = (path: string) => page.url.pathname.startsWith(path);

  let button: HTMLButtonElement | undefined = $state();
  let menu: HTMLElement | undefined = $state();
  let position = $state("");

  // A popover sits outside the header, so it's told where the button is each time it opens
  function place() {
    const { bottom, right } = button!.getBoundingClientRect();
    const fromRight = document.documentElement.clientWidth - right;
    position = `top: ${bottom + window.scrollY + 8}px; right: ${fromRight}px`;
  }

  async function logOut() {
    await logout_db();
    await sendToLogin("You have been logged out.", { returnHere: false });
  }
</script>

<button
  type="button"
  bind:this={button}
  popovertarget="{id}-menu"
  aria-label="Account menu"
  class="flex cursor-pointer items-center gap-2 rounded-full py-1 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-base-content"
>
  {#if $currentUserInformation.handle}
    <span class="hidden font-display sm:block"
      >@{$currentUserInformation.handle}</span
    >
  {/if}
  <UserAvatarComponent size={40} />
</button>

<div
  bind:this={menu}
  id="{id}-menu"
  popover="auto"
  style={position}
  onbeforetoggle={(e) => e.newState === "open" && place()}
  class="absolute inset-auto m-0 w-56 rounded-box border-[1.5px] border-base-content/80 bg-base-100 p-2 text-base-content"
>
  <div class="px-3 py-2 leading-tight">
    <p class="truncate font-display font-medium">
      {$currentUserInformation.username}
    </p>
    <p class="truncate text-sm text-base-content/80">
      @{$currentUserInformation.handle}
    </p>
  </div>
  <nav aria-label="Account">
    {#each LINKS as { icon: Icon, title, path } (path)}
      <a
        href={path}
        aria-current={isCurrent(path) ? "page" : undefined}
        onclick={() => menu?.hidePopover()}
        class="flex items-center gap-3 rounded-field px-3 py-2.5 hover:bg-base-200 focus-visible:bg-base-200 {isCurrent(
          path,
        )
          ? 'bg-base-200 font-medium'
          : ''}"
      >
        <Icon size={18} aria-hidden="true" />
        {title}
      </a>
    {/each}
  </nav>
  <button
    type="button"
    onclick={logOut}
    class="flex w-full cursor-pointer items-center gap-3 rounded-field px-3 py-2.5 hover:bg-base-200 focus-visible:bg-base-200"
  >
    <LogOut size={18} aria-hidden="true" />
    Log out
  </button>
</div>
