<!-- frozen: 20261222-2321-client-theme-layout, Gate 2 -->

# Checks

The commands the acceptance criteria name. `<client>` is the absolute path of `src/DMAuth.Client` in the worktree, and `<files>` are absolute paths. Each runs from any folder.

| Name | Command | Pass |
|---|---|---|
| tests | `npm --prefix <client> run test -- <paths from the client folder>` | exit 0 |
| lint | `node <client>/node_modules/eslint/bin/eslint.js --flag v10_config_lookup_from_file <files>` | exit 0 |
| types | `node <client>/node_modules/typescript/bin/tsc -p <client>/tsconfig.app.json --noEmit --incremental false` | no output line names a file the task owns; peers may be mid-edit in the others |
| palette | `grep -rnE '(bg\|text\|border\|ring\|divide\|placeholder\|stroke\|fill\|outline\|shadow\|accent)-(slate\|gray\|zinc\|neutral\|stone\|red\|orange\|amber\|yellow\|lime\|green\|emerald\|teal\|cyan\|sky\|blue\|indigo\|violet\|purple\|fuchsia\|pink\|rose\|black\|white)' <files>` | prints nothing |
| e2e types | `node <client>/node_modules/typescript/bin/tsc --noEmit --ignoreConfig --strict --skipLibCheck --target es2023 --lib ES2023,DOM --module esnext --moduleResolution bundler --typeRoots <client>/node_modules/@types --types node <client>/tests/e2e/*.ts <client>/tests/e2e/fixtures/*.ts` | exit 0 |
| e2e list | `node <client>/node_modules/@playwright/test/cli.js test --list --config <client>/playwright.config.ts` | exit 0 |

In the palette command, `\|` is a plain `|`; the backslash is only for this table.

## Browser check

A criterion that starts "In Chromium" is measured by a script in the measurer's own scratch folder, not by a committed file:

- It starts Vite through its `createServer`, with `root` and `configFile` from the client, a free port of its own, and a `cacheDir` in its scratch folder, so two can run at once. It closes the server when done.
- It loads `chromium` from `@playwright/test` through `createRequire` on the client's `package.json`, and answers every request whose path starts with `/api/` or `/connect/` through `page.route`.
- Production CSP check: it serves `<client>/dist` from its own small server instead of Vite, with `/index.html` for any path that is not a file, and sends the `Content-Security-Policy` value from `infra/iis/dmauth-spa.web.config` with `__API_ORIGIN__` replaced by the server's own origin. Violations are read from `securitypolicyviolation` events, listened for before the page loads.
- "Wide" is a 1280 by 800 window, "phone" is 390 by 800. Text contrast and positions are read from computed styles and bounding boxes.
