// Checks whether nuget.org already holds a given version of a package. The DMAuth.AspNetCore publish
// workflow runs this before it publishes, so it pushes only a version nuget.org lacks, and the Build
// and Test job of the CI/CD workflow runs it on a pull request that changes the package's inputs.
//
// Usage: node .github/scripts/check-package-version.mjs <package id> <version>
//
// It reads https://api.nuget.org/v3-flatcontainer/<package id lowercased>/index.json, the package's
// version list, with one GET that follows redirects and is abandoned after 30 seconds, body included.
// The package id must be letters, digits, dots, hyphens and underscores, starting with a letter or
// digit; the version must be MAJOR.MINOR.PATCH with an optional -<prerelease> suffix of letters,
// digits, dots and hyphens. The arguments are checked before any request is sent.
// Exit status 0: absent. The answer is 404, or a version list without the version; it prints one
// line on stdout.
// Exit status 2: present. The version list holds the version, compared case-insensitively; it prints
// one line on stdout.
// Exit status 1: every refusal (a wrong argument count, package id or version, any other answer
// status, a network failure or the 30-second limit, an answer that is not a version list); it prints
// a one-line reason on stderr and nothing on stdout.
// Imports only Node built-ins and makes its request with the global fetch, so it runs without npm ci.
import process from 'node:process'

const packageIdValue = /^[A-Za-z0-9][A-Za-z0-9_.-]*$/
const versionValue = /^[0-9]+\.[0-9]+\.[0-9]+(-[0-9A-Za-z.-]+)?$/
const requestLimitMilliseconds = 30_000

function fail(reason) {
  console.error(`check-package-version: ${reason}`)
  process.exit(1)
}

function report(line, exitStatus) {
  console.log(`check-package-version: ${line}`)
  process.exitCode = exitStatus
}

function describeCause(error) {
  const candidates = [error?.cause?.code, error?.code, error?.message, error?.name, String(error)]
  return candidates.find((candidate) => typeof candidate === 'string' && candidate !== '') ?? 'unknown error'
}

async function readAnswer(url) {
  const abandon = new AbortController()
  const limit = setTimeout(
    () => abandon.abort(new Error(`no answer within ${requestLimitMilliseconds / 1000} seconds`)),
    requestLimitMilliseconds,
  )
  try {
    const response = await fetch(url, { redirect: 'follow', signal: abandon.signal })
    if (response.status !== 200) {
      await response.body?.cancel()
      return { status: response.status, body: null }
    }

    return { status: response.status, body: await response.text() }
  } catch (error) {
    fail(`could not read ${url} (${describeCause(error)})`)
  } finally {
    clearTimeout(limit)
  }
}

function readVersionList(url, body) {
  const notAVersionList = `the answer from ${url} is not a version list`
  let parsed
  try {
    parsed = JSON.parse(body)
  } catch {
    // Not swallowed: a body that does not parse is refused here as not a version list, the one
    // reason the command line declares for it, so the parser's own message is not reported.
    fail(notAVersionList)
  }

  const versions = parsed !== null && typeof parsed === 'object' ? parsed.versions : undefined
  if (!Array.isArray(versions) || !versions.every((listedVersion) => typeof listedVersion === 'string')) {
    fail(notAVersionList)
  }

  return versions
}

const args = process.argv.slice(2)
if (args.length !== 2) {
  fail(`expected 2 arguments (<package id> <version>), got ${args.length}`)
}

const [packageId, version] = args
if (!packageIdValue.test(packageId)) {
  fail(
    `the package id ${JSON.stringify(packageId)} must be letters, digits, dots, hyphens and underscores, ` +
      'starting with a letter or digit',
  )
}

if (!versionValue.test(version)) {
  fail(`the version ${JSON.stringify(version)} must be MAJOR.MINOR.PATCH with an optional -<prerelease> suffix`)
}

const url = `https://api.nuget.org/v3-flatcontainer/${packageId.toLowerCase()}/index.json`
const answer = await readAnswer(url)

if (answer.status === 404) {
  report(`${packageId} ${version} is not on nuget.org`, 0)
} else if (answer.status !== 200) {
  fail(`nuget.org answered ${answer.status} for ${url}`)
} else {
  const versions = readVersionList(url, answer.body)
  const wantedVersion = version.toLowerCase()
  if (versions.some((listedVersion) => listedVersion.toLowerCase() === wantedVersion)) {
    report(`${packageId} ${version} is already on nuget.org`, 2)
  } else {
    report(`${packageId} ${version} is not on nuget.org`, 0)
  }
}
