<script lang="ts">
  import { page } from "$app/state";
  import type { NavigationItemProp } from "#lib/types/internal.js";

  interface NavigationLargeItemInfo {
    information: NavigationItemProp;
  }
  let { information }: NavigationLargeItemInfo = $props();
  let selected = $derived(
    page.url.pathname.startsWith(information.match ?? information.path),
  );
  const Icon = $derived(information.icon);
</script>

<!-- Phones get a short label under each icon; the sidebar shows full labels once there's room -->
<a
  href={information.path}
  aria-label={information.title}
  aria-current={selected ? "page" : undefined}
  title={information.title}
  class="flex min-w-0 flex-1 flex-col items-center justify-center gap-0.5 rounded-2xl py-1 text-[11px] md:mr-2 md:h-12 md:flex-none md:flex-row md:justify-normal md:gap-2 md:rounded-4xl md:py-0 md:pl-4 md:text-base {selected
    ? 'bg-chosen font-medium text-chosen-content'
    : 'hover:bg-base-300/50'}"
>
  <Icon aria-hidden="true" size={22} />
  <span class="max-w-full truncate md:hidden"
    >{information.short ?? information.title}</span
  >
  <span class="hidden lg:block">{information.title}</span>
</a>
