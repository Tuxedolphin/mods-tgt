<script lang="ts">
  import type { Result } from "ts-results-es";
  import { format_semester_name } from "#lib/utils/formatting_utils.js";
  import type { ShareLinkContents } from "#lib/utils/nusmods_parser.js";

  interface NusModsLinkFieldProps {
    link: string;
    /** What the link holds, or why it can't be used; undefined while the field is empty. */
    result: Result<ShareLinkContents, string> | undefined;
  }
  let { link = $bindable(), result }: NusModsLinkFieldProps = $props();

  const id = $props.id();
</script>

<div class="flex flex-col gap-1">
  <label for="{id}-link" class="text-sm font-medium">NUSMods share link</label>
  <input
    id="{id}-link"
    class="input w-full"
    type="url"
    inputmode="url"
    placeholder="https://nusmods.com/timetable/sem-1/share?…"
    autocomplete="off"
    aria-describedby="{id}-help {id}-status"
    aria-invalid={result?.isErr() ?? false}
    required
    bind:value={link}
  />
  <p id="{id}-help" class="text-xs text-base-content/80">
    On NUSMods, open your timetable, press Share/Sync, and copy the link.
  </p>
  <!-- Polite, so the preview is read once typing settles rather than on every key -->
  <div id="{id}-status" aria-live="polite" class="text-sm">
    {#if result?.isErr()}
      <p class="text-error-text">{result.error}</p>
    {:else if result?.isOk()}
      <p class="text-success-text">
        Found {result.value.moduleCodes.length}
        {result.value.moduleCodes.length === 1 ? "module" : "modules"} for {format_semester_name(
          result.value.semester,
        )}: {result.value.moduleCodes
          .map((code) =>
            result.value.taCodes.includes(code) ? `${code} (TA)` : code,
          )
          .join(", ")}
      </p>
      {#if result.value.outdated.length > 0}
        <p class="text-xs text-base-content/80">
          Left out, as the link is in an old NUSMods format: {result.value.outdated.join(
            ", ",
          )}. Open it on NUSMods and copy the new link to include them.
        </p>
      {/if}
      {#if result.value.withoutClasses.length > 0}
        <p class="text-xs text-base-content/80">
          No classes in the link for {result.value.withoutClasses.join(", ")},
          so only your module list will show {result.value.withoutClasses
            .length === 1
            ? "it"
            : "them"}.
        </p>
      {/if}
    {/if}
  </div>
</div>
