<script lang="ts">
  import { check_handle } from "$lib/utils/db_operations";

  interface HandleFieldProps {
    value: string;
    /** Set while the handle is known to be unusable, so the form can block saving. */
    invalid?: boolean;
  }
  let { value = $bindable(), invalid = $bindable(false) }: HandleFieldProps =
    $props();

  type Status =
    | { kind: "idle" }
    | { kind: "checking" }
    | { kind: "ok" }
    | { kind: "error"; message: string };
  let status: Status = $state({ kind: "idle" });
  $effect(() => {
    invalid = status.kind === "error";
  });

  const REASONS: Record<string, string> = {
    tooShort: "Handles need at least 4 characters.",
    tooLong: "Handles can have at most 16 characters.",
    invalidFormat:
      "Use lowercase letters, numbers, - or _, starting with a letter and ending with a letter or number.",
    reserved: "That handle is reserved. Please pick another.",
    taken: "That handle is taken. Please pick another.",
  };

  let timer: ReturnType<typeof setTimeout> | undefined;
  let latest = 0;

  // Only after the user types, so nobody is told off for the handle they were given
  function oninput() {
    clearTimeout(timer);
    status = { kind: "checking" };
    const request = ++latest;
    timer = setTimeout(async () => {
      const result = await check_handle(value.trim().toLowerCase());
      // A slower reply for an older handle must not overwrite the current one
      if (request !== latest) return;
      if (result.isErr()) {
        status = { kind: "error", message: result.error };
      } else if (!result.value.available) {
        status = {
          kind: "error",
          message:
            REASONS[result.value.reason ?? ""] ??
            "That handle can't be used. Please pick another.",
        };
      } else {
        status = { kind: "ok" };
      }
    }, 400);
  }
</script>

<fieldset class="fieldset">
  <legend class="fieldset-legend">Your handle</legend>
  <label class="input">
    <span class="text-base-content/80">@</span>
    <input
      aria-label="Your handle"
      type="text"
      autocomplete="username"
      autocapitalize="none"
      spellcheck="false"
      maxlength="16"
      bind:value
      {oninput}
      aria-invalid={status.kind === "error"}
      aria-describedby="handle-status"
    />
  </label>
  <p id="handle-status" class="label min-h-5" aria-live="polite">
    {#if status.kind === "checking"}
      <span class="italic">Checking…</span>
    {:else if status.kind === "error"}
      <span class="text-error-text">{status.message}</span>
    {:else if status.kind === "ok"}
      <span class="text-success-text">That handle is available.</span>
    {/if}
  </p>
</fieldset>
