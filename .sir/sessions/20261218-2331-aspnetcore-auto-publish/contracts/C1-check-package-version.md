<!-- frozen: 20261218-2331-aspnetcore-auto-publish, Gate 2 -->

# C1 — `check-package-version.mjs` command line

Defined by T1. Called by T2 (the publish workflow's build job) and T3 (the pull-request check in `CI/CD`'s `Build and Test` job). Described by T4 only through what C2 says the workflows do.
Markdown fallback: a command-line interface has no interface-file form in this repository. The in-tree declaration is the script's own header comment (T1 criterion 1), which every workflow reader can open; no file under `.sir/` is cited from the product.

## O1. Invocation

```
node .github/scripts/check-package-version.mjs <package id> <version>
```

- Exactly two arguments. Callers pass the id `DMAuth.AspNetCore` and the value `dotnet msbuild src/DMAuth.AspNetCore/DMAuth.AspNetCore.csproj -getProperty:Version` prints.
- `<package id>`: non-null, matches `^[A-Za-z0-9][A-Za-z0-9_.-]*$`.
- `<version>`: non-null, matches `^[0-9]+\.[0-9]+\.[0-9]+(-[0-9A-Za-z.-]+)?$`, the rule `check-package-tag.mjs` held at b53592b (its line 17).
- Arguments are checked in this order, and the first failure is the one reported: count, then id, then version. A refused invocation sends no request.
- Imports only Node built-ins (`node:`-prefixed specifiers) and makes its one request with the global `fetch`, so it runs with no `npm ci`.

## O2. The request

- One `GET https://api.nuget.org/v3-flatcontainer/<id lowercased>/index.json`. Redirects are followed; the final answer is what is classified.
- The request, its body included, is abandoned after 30 seconds; an abandoned request is a network failure (O5, R5).

## O3. Report: absent — exit status 0

When the answer is 404, or 200 with a version list that does not contain the version.

- stdout, exactly one line: `check-package-version: <package id> <version> is not on nuget.org`
- stderr: nothing.
- `<package id>` and `<version>` are printed as given, not lowercased and not quoted.

## O4. Report: present — exit status 2

When the answer is 200 and its version list contains the version. Comparison: the version lowercased equals an entry of `versions` lowercased (the flat container lists lowercased, normalized versions).

- stdout, exactly one line: `check-package-version: <package id> <version> is already on nuget.org`
- stderr: nothing.

## O5. Refusal — exit status 1

stdout: nothing. stderr: exactly one line, `check-package-version: <reason>`. `<json x>` below is `JSON.stringify(x)`.

| Case | `<reason>` |
|---|---|
| R1 wrong argument count | `expected 2 arguments (<package id> <version>), got <n>` |
| R2 id fails O1's rule | `the package id <json id> must be letters, digits, dots, hyphens and underscores, starting with a letter or digit` |
| R3 version fails O1's rule | `the version <json version> must be MAJOR.MINOR.PATCH with an optional -<prerelease> suffix` |
| R4 answer status other than 200 or 404 | `nuget.org answered <status> for <url>` |
| R5 network failure or the 30-second limit | `could not read <url> (<cause>)`, `<cause>` a non-empty error code, name or message |
| R6 200 whose body is not a JSON object with a `versions` array of strings | `the answer from <url> is not a version list` |

`<url>` is O2's URL. No error is swallowed: every failure the script meets ends in one of R1-R6.

## Consumer rule

Exit status 0 and 2 are the only reports. A caller treats every other status as a failure of its step, which also covers a status Node itself produces (an uncaught error exits 1).
