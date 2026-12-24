<script lang="ts">
  const { theme }: { theme: string } = $props();
</script>

<!-- A corner of the planner in one theme; daisyUI scopes a theme's colours to any element -->
<div
  data-theme={theme}
  class="flex h-20 flex-1 gap-1 overflow-hidden bg-base-100 p-1.5 text-base-content"
  aria-hidden="true"
>
  <div class="w-3 rounded-sm bg-base-200"></div>
  <div class="grid flex-1 grid-cols-2 grid-rows-3 gap-1">
    <div class="row-span-2 rounded-sm border border-ink bg-sky-400"></div>
    <div class="rounded-sm border border-ink bg-together"></div>
    <div class="row-span-2 rounded-sm border border-ink bg-pink-400"></div>
    <div class="rounded-sm bg-primary"></div>
  </div>
</div>
