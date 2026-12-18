// Checks that a pushed release tag names the version the DMAuth.AspNetCore package is built with.
// The release tag is aspnetcore-v<version>, <version> being the Version property of
// src/DMAuth.AspNetCore/DMAuth.AspNetCore.csproj exactly (dotnet msbuild -getProperty:Version prints
// it), so a tag pushed for any other version would publish a package that does not match its tag.
// The publish workflow for DMAuth.AspNetCore runs this before it builds, packs or pushes anything.
//
// Usage: node .github/scripts/check-package-tag.mjs <tag> <package version>
//
// The version must be MAJOR.MINOR.PATCH with an optional -<prerelease> suffix of letters, digits,
// dots and hyphens. The check passes only when the tag is exactly aspnetcore-v<package version>.
// It prints one line and exits 0 on a match, or prints a one-line reason on stderr and exits 1 on
// any other input, a missing or extra argument included.
// Imports only Node built-ins, so it runs without npm ci.
import process from 'node:process'

const tagPrefix = 'aspnetcore-v'
const packageVersionValue = /^[0-9]+\.[0-9]+\.[0-9]+(-[0-9A-Za-z.-]+)?$/

function fail(reason) {
  console.error(`check-package-tag: ${reason}`)
  process.exit(1)
}

const args = process.argv.slice(2)
if (args.length !== 2) {
  fail(`expected 2 arguments (<tag> <package version>), got ${args.length}`)
}

const [tag, packageVersion] = args
if (!packageVersionValue.test(packageVersion)) {
  fail(
    `the package version ${JSON.stringify(packageVersion)} must be MAJOR.MINOR.PATCH with an optional -<prerelease> suffix`,
  )
}

const expectedTag = tagPrefix + packageVersion
if (tag !== expectedTag) {
  fail(
    `the tag ${JSON.stringify(tag)} does not match the package version ${JSON.stringify(packageVersion)}: ` +
      `the release tag for this version is ${JSON.stringify(expectedTag)}`,
  )
}

console.log(`check-package-tag: the tag ${JSON.stringify(tag)} matches the package version ${JSON.stringify(packageVersion)}`)
