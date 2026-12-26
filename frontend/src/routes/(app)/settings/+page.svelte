<script lang="ts">
  import { onMount } from "svelte";
  import LoadError from "#lib/components/UtilityComponents/LoadError.svelte";
  import PageHeading from "#lib/components/PageHeading.svelte";
  import { currentUserInformation } from "#lib/shared/shared.svelte.js";
  import { notify } from "#lib/stores/toasts.js";
  import {
    DARK_THEME,
    DEFAULT_THEME,
    OWN_THEMES,
    SYSTEM_THEME,
  } from "#lib/theme/theme.svelte.js";
  import type { Profile } from "#lib/types/db_raw_types.js";
  import {
    get_user_info,
    update_user_preferences,
  } from "#lib/utils/db_operations.js";
  import { daisy_ui_themes } from "#lib/utils/frontend_utils.js";
  import ThemeSample from "./ThemeSample.svelte";

  let profile: Profile | undefined = $state();
  const CHOICES = [
    {
      value: SYSTEM_THEME,
      label: "Match my device",
      samples: [DEFAULT_THEME, DARK_THEME],
    },
    ...OWN_THEMES.map((own) => ({ ...own, samples: [own.value] })),
  ];
  const others = daisy_ui_themes.toSorted();

  let load_error = $state("");
  async function load() {
    load_error = "";
    const loaded = await get_user_info();
    if (loaded.isOk()) {
      profile = loaded.value;
      savedTheme = profile.defaultTheme;
    } else load_error = loaded.error;
  }
  onMount(load);

  /** What the server has, to go back to if a change isn't saved. */
  let savedTheme: Profile["defaultTheme"] = null;
  let saving = false;

  function show(theme: Profile["defaultTheme"]) {
    profile!.defaultTheme = theme;
    $currentUserInformation.defaultTheme = theme;
  }

  /** Changes at once and saves behind it, one request at a time so the last choice is what's kept. */
  async function choose(theme: string) {
    if (!profile || !theme || theme === profile.defaultTheme) return;
    show(theme);
    if (saving) return;
    saving = true;
    while (profile.defaultTheme !== savedTheme) {
      const wanted = profile.defaultTheme;
      const saved = await update_user_preferences($state.snapshot(profile));
      if (saved.isErr()) {
        show(savedTheme);
        notify.error(`Your theme wasn't saved: ${saved.error}`);
        break;
      }
      savedTheme = wanted;
      if (profile.defaultTheme === savedTheme) notify.success("Theme saved.");
    }
    saving = false;
  }
</script>

<PageHeading title="Settings" />

{#if profile}
  <fieldset class="max-w-2xl">
    <legend class="mb-2 font-display text-lg font-semibold">Theme</legend>
    <div class="grid gap-3 sm:grid-cols-3">
      {#each CHOICES as { value, label, samples } (value)}
        <label
          class="cursor-pointer overflow-hidden rounded-box border-[1.5px] border-base-content/80 has-checked:outline-3 has-checked:outline-offset-2 has-checked:outline-primary has-focus-visible:ring-2 has-focus-visible:ring-base-content"
        >
          <span class="flex">
            {#each samples as theme (theme)}<ThemeSample {theme} />{/each}
          </span>
          <span
            class="flex items-center gap-2 border-t-[1.5px] border-base-content/80 p-2 text-sm"
          >
            <input
              type="radio"
              name="theme"
              class="radio radio-sm"
              {value}
              checked={profile.defaultTheme === value}
              onchange={() => choose(value)}
            />
            {label}
          </span>
        </label>
      {/each}
    </div>
  </fieldset>

  <label class="fieldset-legend mt-8" for="settings-theme">More themes</label>
  <select
    id="settings-theme"
    class="select"
    value={others.includes(profile.defaultTheme ?? "")
      ? profile.defaultTheme
      : ""}
    onchange={(e) => choose(e.currentTarget.value)}
  >
    <option value="" disabled>Pick another</option>
    {#each others as theme (theme)}
      <option value={theme} class="capitalize">{theme}</option>
    {/each}
  </select>
{:else if load_error}
  <LoadError message={load_error} onretry={load} />
{:else}
  <div role="status" aria-label="Loading settings" class="max-w-2xl">
    <div class="mt-1 mb-3 h-5 w-20 skeleton"></div>
    <div class="grid gap-3 sm:grid-cols-3">
      {#each CHOICES as { value } (value)}
        <div class="h-28 skeleton"></div>
      {/each}
    </div>
    <div class="mt-10 h-4 w-24 skeleton"></div>
    <div class="mt-3 h-10 w-xs max-w-full skeleton"></div>
  </div>
{/if}
