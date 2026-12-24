<div
  role="status"
  aria-label="Loading timetables"
  class="mt-4 grid grid-cols-2 gap-x-4 gap-y-6 md:grid-cols-3 md:gap-x-6 xl:grid-cols-4"
>
  {#each { length: 4 }, i (i)}
    <div class="flex flex-col gap-2" aria-hidden="true">
      <div class="aspect-[200/132] skeleton"></div>
      <div class="h-5 w-32 max-w-full skeleton"></div>
      <div class="h-4 w-24 max-w-full skeleton"></div>
    </div>
  {/each}
</div>
