<script lang="ts">
  import PageHeading from "$lib/components/PageHeading.svelte";
  import { notify } from "$lib/stores/toasts";
  import { onDestroy, onMount } from "svelte";
  import {
    get_user_info,
    update_user_preferences,
  } from "$lib/utils/db_operations";
  import { currentUserInformation } from "$lib/shared/shared.svelte";
  import { type Profile } from "$lib/types/db_raw_types";
  import { setTheme } from "mode-watcher";
  import { daisy_ui_themes } from "$lib/utils/frontend_utils";

  let current_user_info: Profile | undefined = $state();
  // The last saved settings, restored on leaving so an unsaved theme preview doesn't stick
  let saved_theme: Profile["defaultTheme"] | undefined;
  let loading = $state(false);
  let current_themes = $derived(daisy_ui_themes.toSorted());
  onMount(async () => {
    const user_info = await get_user_info();

    if (user_info.isOk()) {
      current_user_info = user_info.value;
      saved_theme = user_info.value.defaultTheme;
    } else {
      notify.error(user_info.error);
    }
  });

  async function update_account() {
    loading = true;

    const change_preferences = await update_user_preferences(
      current_user_info!,
    );

    loading = false;
    if (change_preferences.isErr()) {
      notify.error(change_preferences.error);
      return;
    }

    saved_theme = current_user_info?.defaultTheme;
    notify.success("Settings saved.");
  }

  onDestroy(() => {
    if (saved_theme !== undefined) {
      $currentUserInformation.defaultTheme = saved_theme;
    }
  });
</script>

<PageHeading title="Settings" />
<hr class="my-2 h-px border-0 bg-gray-200" />

{#if current_user_info}
  <fieldset class="fieldset">
    <legend class="fieldset-legend">Theme</legend>
    <select
      aria-label="Theme"
      class="select capitalize"
      bind:value={current_user_info.defaultTheme}
      onchange={() => {
        setTheme(current_user_info!.defaultTheme!);
      }}
    >
      {#each current_themes as theme_preference}
        <option value={theme_preference}
          ><p class="capitalize">{theme_preference}</p></option
        >
      {/each}
    </select>
  </fieldset>

  <fieldset class="fieldset">
    <button
      onclick={async () => {
        await update_account();
      }}
      class="btn max-w-xs btn-primary"
      disabled={loading}>Save changes</button
    >
  </fieldset>
{/if}
