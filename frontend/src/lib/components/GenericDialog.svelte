<script lang="ts">
  import { X } from "@lucide/svelte";
  import type { Snippet } from "svelte";

  interface GenericDialogProps {
    dialog?: HTMLDialogElement;
    /** Runs however the dialog closes: close button, Esc, backdrop or code. */
    closeHandler?: () => void;
    /** Use "alertdialog" for confirmations that need an answer. */
    role?: "dialog" | "alertdialog";
    /** The dialog's accessible name; usually the same as its heading. */
    label: string;
    children: Snippet;
  }
  let {
    dialog = $bindable(),
    closeHandler,
    role = "dialog",
    label,
    children,
  }: GenericDialogProps = $props();
</script>

<!-- Open with dialog.showModal() so focus is trapped and the page behind is inert -->
<dialog
  bind:this={dialog}
  class="modal"
  {role}
  aria-label={label}
  onclose={() => closeHandler?.()}
>
  <div class="modal-box">
    <form method="dialog">
      <button
        class="btn absolute top-2 right-2 btn-circle btn-ghost btn-sm"
        aria-label="Close"><X size={18} /></button
      >
    </form>
    {@render children()}
  </div>
  <!-- Clicking outside closes; the close button above is the accessible way -->
  <form method="dialog" class="modal-backdrop" aria-hidden="true">
    <button tabindex="-1">close</button>
  </form>
</dialog>
