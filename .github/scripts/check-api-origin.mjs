// Checks that the SPA's API base URL has the one origin the SPA's Content-Security-Policy admits.
// bootstrap-dmauth writes https://<apiHostName> into the SPA's connect-src, reading apiHostName from
// infra/dmauth.bicepparam, so a build whose VITE_API_BASE_URL has any other origin would be blocked
// by the browser on every API call. The Package the SPA job of the CI/CD workflow runs this before
// it builds or uploads.
//
// Usage: node .github/scripts/check-api-origin.mjs <api base url> <parameter file>
//
// The parameter file must hold exactly one line of the form param apiHostName = '<host>'
// (LF or CRLF line endings). The check passes when the URL's origin is exactly https://<host>.
// It prints one line and exits 0 on a match, or prints a one-line reason and exits 1 otherwise.
// Imports only Node built-ins, so it runs without npm ci.
import { readFileSync } from 'node:fs'
import process from 'node:process'

const apiHostNameLine = /^param apiHostName = '([^']+)'$/

function fail(reason) {
  console.error(`check-api-origin: ${reason}`)
  process.exit(1)
}

function readApiHostName(parameterFilePath) {
  let content
  try {
    content = readFileSync(parameterFilePath, 'utf8')
  } catch (error) {
    fail(`cannot read the parameter file ${JSON.stringify(parameterFilePath)} (${error.code ?? error.message})`)
  }

  const hostNames = content
    .split(/\r?\n/)
    .flatMap((line) => {
      const match = apiHostNameLine.exec(line)
      return match ? [match[1]] : []
    })

  if (hostNames.length !== 1) {
    fail(
      `expected exactly one line "param apiHostName = '<host>'" in ${JSON.stringify(parameterFilePath)}, found ${hostNames.length}`,
    )
  }

  return hostNames[0]
}

function readOrigin(apiBaseUrl) {
  try {
    return new URL(apiBaseUrl).origin
  } catch {
    fail(`the API base URL ${JSON.stringify(apiBaseUrl)} is not an absolute URL`)
  }
}

const args = process.argv.slice(2)
if (args.length !== 2) {
  fail(`expected 2 arguments (<api base url> <parameter file>), got ${args.length}`)
}

const [apiBaseUrl, parameterFilePath] = args
const expectedOrigin = 'https://' + readApiHostName(parameterFilePath)
const actualOrigin = readOrigin(apiBaseUrl)

if (actualOrigin !== expectedOrigin) {
  fail(
    `the API base URL ${JSON.stringify(apiBaseUrl)} has origin ${JSON.stringify(actualOrigin)}, ` +
      `but the SPA's Content-Security-Policy admits only ${JSON.stringify(expectedOrigin)} (apiHostName in ${JSON.stringify(parameterFilePath)})`,
  )
}

console.log(
  `check-api-origin: the API base URL's origin ${JSON.stringify(actualOrigin)} matches apiHostName in ${JSON.stringify(parameterFilePath)}`,
)
