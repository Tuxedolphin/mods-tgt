<script lang="ts">
  import { currentUserInformation } from "#lib/shared/shared.svelte.js";
</script>

<h1 class="line-clamp-2 text-2xl font-semibold wrap-anywhere max-sm:text-xl">
  {$currentUserInformation.username
    ? `Welcome, ${$currentUserInformation.username}`
    : "Welcome"}
</h1>
