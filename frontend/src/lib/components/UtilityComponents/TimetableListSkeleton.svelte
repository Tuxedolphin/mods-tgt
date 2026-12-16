<div role="status" aria-label="Loading timetables" class="flex flex-col gap-2">
  {#each { length: 4 }, i (i)}
    <div
      class="flex items-center gap-3 rounded-box border border-base-300 p-3"
      aria-hidden="true"
    >
      <div class="flex flex-1 flex-col gap-2">
        <div class="h-4 w-48 max-w-full skeleton"></div>
        <div class="h-3 w-64 max-w-full skeleton"></div>
      </div>
      <div class="size-8 skeleton"></div>
    </div>
  {/each}
</div>
