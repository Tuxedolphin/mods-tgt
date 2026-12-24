<script lang="ts">
  /** The page's heading, also used for the browser tab title. */
  let { title, heading = title }: { title: string; heading?: string } =
    $props();
</script>

<svelte:head><title>{title} · Mods Together</title></svelte:head>
<h1 class="mb-4 text-2xl font-semibold">{heading}</h1>
