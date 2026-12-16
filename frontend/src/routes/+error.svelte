<script lang="ts">
  import { page } from "$app/state";
  import { resolve } from "$app/paths";
  import mods_tgt_thinking from "$lib/assets/mods_tgt_thinking.png?enhanced";

  const notFound = $derived(page.status === 404);
</script>

<svelte:head>
  <title
    >{notFound ? "Page not found" : "Something went wrong"} · Mods Together</title
  >
</svelte:head>

<main
  class="flex min-h-screen flex-col items-center justify-center gap-3 p-8 text-center"
>
  <enhanced:img class="w-48" src={mods_tgt_thinking} alt="" />
  <h1 class="text-2xl font-semibold">
    {notFound ? "We couldn't find that page" : "Something went wrong"}
  </h1>
  <p class="max-w-prose text-base-content/80">
    {notFound
      ? "The link may be old or mistyped."
      : "Please try again in a moment. If it keeps happening, let us know."}
  </p>
  <div class="flex gap-2">
    <a class="btn btn-primary" href={resolve("/(app)/home")}
      >Go to your timetables</a
    >
    {#if !notFound}
      <a class="btn btn-ghost" href={resolve("/(app)/report-issue")}
        >Report an issue</a
      >
    {/if}
  </div>
</main>
