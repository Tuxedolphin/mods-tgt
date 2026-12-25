<script lang="ts">
  import PageHeading from "#lib/components/PageHeading.svelte";
</script>

<PageHeading title="Report an issue" />

<div class="flex max-w-prose flex-col gap-4">
  <p>
    Sorry something went wrong. You can tell us about it in any of these ways:
  </p>
  <ul class="flex list-disc flex-col gap-2 pl-5">
    <li>
      Open an issue on <a
        class="link"
        target="_blank"
        rel="noopener"
        href="https://github.com/Tuxedolphin/mods-tgt/issues">GitHub</a
      >
    </li>
    <li>
      Fill in our <a
        href="https://forms.gle/xe9v1qxjZo28kgT66"
        class="link"
        target="_blank"
        rel="noopener">Google Form</a
      >
    </li>
    <li>
      Email <a href="mailto:help@mods-tgt.com" class="link">help@mods-tgt.com</a
      >
    </li>
  </ul>
  <p>
    It helps a lot to know what you did, what you expected to happen, and any
    error message you saw.
  </p>
</div>
