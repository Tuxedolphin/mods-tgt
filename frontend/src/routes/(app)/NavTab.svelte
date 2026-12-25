<script lang="ts">
  import { page } from "$app/state";
  import type { NavigationItemProp } from "#lib/types/internal.js";

  let { item }: { item: NavigationItemProp } = $props();
  const selected = $derived(
    page.url.pathname.startsWith(item.match ?? item.path),
  );
  const Icon = $derived(item.icon);
</script>

<!-- The current tab covers the header's bottom line, so it reads as one sheet with the page -->
<a
  href={item.path}
  aria-label={item.title}
  aria-current={selected ? "page" : undefined}
  class="-mb-[1.5px] flex items-center justify-center gap-2 rounded-t-xl border-[1.5px] border-b-0 py-2.5 font-display focus-visible:outline-2 focus-visible:-outline-offset-4 focus-visible:outline-base-content max-md:flex-1 md:px-5 {selected
    ? 'border-base-content/80 bg-base-100 font-medium'
    : 'border-transparent hover:bg-base-300/50'}"
>
  <Icon aria-hidden="true" size={18} class="md:hidden" />
  <span class="md:hidden">{item.short ?? item.title}</span>
  <span class="hidden md:inline">{item.title}</span>
</a>
