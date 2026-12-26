<!-- Mirrors TimetableList so nothing jumps when the timetables arrive -->
<div role="status" aria-label="Loading timetables">
  <div class="mt-1 mb-4 h-5 w-52 skeleton"></div>
  <div
    class="grid grid-cols-2 gap-x-4 gap-y-6 md:grid-cols-3 md:gap-x-6 xl:grid-cols-4"
    aria-hidden="true"
  >
    {#each { length: 4 }, i (i)}
      <div>
        <div class="aspect-[200/132] skeleton"></div>
        <div class="mt-2 h-4 w-32 max-w-full skeleton"></div>
        <div class="mt-2 h-3.5 w-24 max-w-full skeleton"></div>
      </div>
    {/each}
  </div>
</div>
