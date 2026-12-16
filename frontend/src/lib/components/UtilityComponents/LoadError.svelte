<script lang="ts">
  let { message, onretry }: { message: string; onretry: () => void } = $props();
</script>

<div role="alert" class="my-4 alert alert-soft alert-error text-base-content">
  <span>{message}</span>
  <button class="btn btn-sm" onclick={onretry}>Try again</button>
</div>
