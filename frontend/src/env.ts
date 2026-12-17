import { defineEnvVars } from "@sveltejs/kit/env";

/** Set when the site is built; see `.env.example`. */
export const variables = defineEnvVars({
  PUBLIC_DB_LINK: {
    public: true,
    static: true,
    description: "Address of the backend API",
  },
  PUBLIC_VERSION_NUMBER: { public: true, static: true },
  PUBLIC_GITHUB_SHA_VALUE: { public: true, static: true },
});
