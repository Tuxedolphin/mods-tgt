<script lang="ts">
  import { currentUserInformation } from "#lib/shared/shared.svelte.js";
</script>

<h1 class="truncate text-xl font-semibold">
  {$currentUserInformation.username
    ? `Welcome, ${$currentUserInformation.username}`
    : "Welcome"}
</h1>
