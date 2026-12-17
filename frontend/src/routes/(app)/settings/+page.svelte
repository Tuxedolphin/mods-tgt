<script lang="ts">
  import PageHeading from "#lib/components/PageHeading.svelte";
  import { notify } from "#lib/stores/toasts.js";
  import { onDestroy, onMount } from "svelte";
  import {
    get_user_info,
    update_user_preferences,
  } from "#lib/utils/db_operations.js";
  import { currentUserInformation } from "#lib/shared/shared.svelte.js";
  import { type Profile } from "#lib/types/db_raw_types.js";
  import { daisy_ui_themes } from "#lib/utils/frontend_utils.js";
  import { OWN_THEMES, SYSTEM_THEME } from "#lib/theme/theme.svelte.js";

  let current_user_info: Profile | undefined = $state();
  // The last saved settings, restored on leaving so an unsaved theme preview doesn't stick
  let saved_theme: Profile["defaultTheme"] | undefined;
  let loading = $state(false);
  const themes = daisy_ui_themes.toSorted();

  onMount(async () => {
    const user_info = await get_user_info();

    if (user_info.isOk()) {
      current_user_info = user_info.value;
      saved_theme = user_info.value.defaultTheme;
    } else {
      notify.error(user_info.error);
    }
  });

  // The root layout applies whatever theme the profile holds, so previewing is just setting it
  function preview(theme: string) {
    $currentUserInformation.defaultTheme = theme;
  }

  async function update_account() {
    if (!current_user_info || loading) return;
    loading = true;
    const change_preferences = await update_user_preferences(current_user_info);
    loading = false;
    if (change_preferences.isErr()) {
      notify.error(change_preferences.error);
      return;
    }

    saved_theme = current_user_info.defaultTheme;
    notify.success("Settings saved.");
  }

  onDestroy(() => {
    if (saved_theme !== undefined) {
      $currentUserInformation.defaultTheme = saved_theme;
    }
  });
</script>

<svelte:head><title>Settings · Mods Together</title></svelte:head>

<PageHeading title="Settings" />
<hr class="my-2 border-base-300" />

{#if current_user_info}
  <form
    onsubmit={(e) => {
      e.preventDefault();
      void update_account();
    }}
  >
    <fieldset class="fieldset">
      <label class="fieldset-legend" for="settings-theme">Theme</label>
      <select
        id="settings-theme"
        class="select"
        bind:value={current_user_info.defaultTheme}
        onchange={(e) => preview(e.currentTarget.value)}
      >
        <option value={SYSTEM_THEME} class="normal-case"
          >Match my device (light or dark)</option
        >
        {#each OWN_THEMES as { value, label } (value)}
          <option {value} class="normal-case">{label}</option>
        {/each}
        {#each themes as theme (theme)}
          <option value={theme} class="capitalize">{theme}</option>
        {/each}
      </select>
    </fieldset>

    <button
      type="submit"
      class="btn mt-2 max-w-xs btn-primary"
      disabled={loading}
    >
      {#if loading}<span class="loading loading-xs loading-spinner"></span>{/if}
      Save changes
    </button>
  </form>
{:else}
  <div role="status" aria-label="Loading settings" class="flex flex-col gap-2">
    <div class="h-4 w-16 skeleton"></div>
    <div class="h-10 w-60 skeleton"></div>
  </div>
{/if}
