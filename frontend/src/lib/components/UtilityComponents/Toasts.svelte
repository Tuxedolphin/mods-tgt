<script lang="ts">
  import { X } from "@lucide/svelte";
  import { dismissToast, toasts } from "$lib/stores/toasts";

  const alertClass = {
    success: "alert-success",
    error: "alert-error",
    info: "alert-info",
  };
</script>

<!-- Two live regions so errors interrupt screen readers and the rest wait their turn -->
<div class="toast toast-end toast-bottom z-50">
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
    <button
      class="btn btn-circle btn-ghost btn-xs"
      aria-label="Dismiss"
      onclick={() => dismissToast(toast.id)}
    >
      <X size={14} />
    </button>
  </div>
{/snippet}
