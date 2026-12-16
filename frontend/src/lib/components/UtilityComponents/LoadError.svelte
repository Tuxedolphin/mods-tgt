<script lang="ts">
  let { message, onretry }: { message: string; onretry: () => void } = $props();
</script>

<div role="alert" class="alert alert-error alert-soft my-4">
  <span>{message}</span>
  <button class="btn btn-sm" onclick={onretry}>Try again</button>
</div>
