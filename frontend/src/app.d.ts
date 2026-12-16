// See https://svelte.dev/docs/kit/types#app.d.ts
/** biome-ignore-all lint/style/noNamespace: auto generated file */
// for information about these interfaces
declare global {
  namespace App {
    interface Platform {
      env: Env;
      ctx: ExecutionContext;
      caches: CacheStorage;
      cf?: IncomingRequestCfProperties;
    }

    interface PageState {
      /** The deleted account's name, for the goodbye page. */
      farewellName?: string;
    }
  }
}

export {};
