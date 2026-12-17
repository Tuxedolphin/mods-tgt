<script lang="ts">
  import { X } from "@lucide/svelte";
  import {
    dismissToast,
    pauseToasts,
    resumeToasts,
    toasts,
  } from "#lib/stores/toasts.js";

  let hovered = false;
  let focused = false;
  const sync = () => (hovered || focused ? pauseToasts() : resumeToasts());

  const alertClass = {
    success: "alert-success",
    error: "alert-error",
    info: "alert-info",
  };
</script>

<!-- Two live regions so errors interrupt screen readers and the rest wait their turn -->
<div
  class="toast toast-end toast-bottom z-50"
  role="region"
  aria-label="Notifications"
  onmouseenter={() => ((hovered = true), sync())}
  onmouseleave={() => ((hovered = false), sync())}
  onfocusin={() => ((focused = true), sync())}
  onfocusout={() => ((focused = false), sync())}
>
  <div role="alert" class="flex flex-col gap-2">
    {#each $toasts.filter((t) => t.kind === "error") as toast (toast.id)}
      {@render item(toast)}
    {/each}
  </div>
  <div role="status" class="flex flex-col gap-2">
    {#each $toasts.filter((t) => t.kind !== "error") as toast (toast.id)}
      {@render item(toast)}
    {/each}
  </div>
</div>

{#snippet item(toast: (typeof $toasts)[number])}
  <div class="alert {alertClass[toast.kind]} max-w-sm shadow">
    <span class="text-wrap">{toast.message}</span>
    {#if toast.action}
      <button
        type="button"
        class="btn btn-sm"
        onclick={() => {
          toast.action?.run();
          dismissToast(toast.id);
        }}>{toast.action.label}</button
      >
    {/if}
    <button
      type="button"
      class="btn btn-circle btn-ghost btn-sm"
      aria-label="Dismiss notification"
      onclick={() => dismissToast(toast.id)}
    >
      <X size={14} aria-hidden="true" />
    </button>
  </div>
{/snippet}
