// Computes the build version MAJOR.MINOR.PATCH+<sha7> that the CI/CD workflow stamps on the API
// and the SPA. MAJOR.MINOR is the DmAuthMajorMinorVersion property in Directory.Build.props, PATCH
// is the first-parent commit count of the built commit (git rev-list --count --first-parent HEAD),
// and sha7 is the first 7 characters of its sha. The Compute the version job of the CI/CD workflow
// runs this once per run and hands the result to both package jobs.
//
// Usage: node .github/scripts/compute-version.mjs <props file> <first-parent commit count> <commit sha>
//
// The props file must hold exactly one DmAuthMajorMinorVersion element, outside XML comments, whose
// value is <digits>.<digits> (LF or CRLF line endings). The count must be digits only, and the sha
// 7 to 40 lowercase hexadecimal characters. On valid input it prints the version and exits 0; on any
// invalid input it prints nothing on stdout, a one-line reason on stderr, and exits 1.
// Imports only Node built-ins, so it runs without npm ci.
import { readFileSync } from 'node:fs'
import process from 'node:process'

const xmlComment = /<!--[\s\S]*?-->/g
const majorMinorOpeningTag = /<DmAuthMajorMinorVersion(?=[\s/>])/g
const majorMinorElement = /<DmAuthMajorMinorVersion>([^<]*)<\/DmAuthMajorMinorVersion>/
const majorMinorValue = /^[0-9]+\.[0-9]+$/
const commitCountValue = /^[0-9]+$/
const commitShaValue = /^[0-9a-f]{7,40}$/

function fail(reason) {
  console.error(`compute-version: ${reason}`)
  process.exit(1)
}

function readMajorMinor(propsFilePath) {
  let content
  try {
    content = readFileSync(propsFilePath, 'utf8')
  } catch (error) {
    fail(`cannot read the props file ${JSON.stringify(propsFilePath)} (${error.code ?? error.message})`)
  }

  const uncommented = content.replace(xmlComment, '')
  const elementCount = uncommented.match(majorMinorOpeningTag)?.length ?? 0
  if (elementCount !== 1) {
    fail(
      `expected exactly one DmAuthMajorMinorVersion element in ${JSON.stringify(propsFilePath)}, found ${elementCount}`,
    )
  }

  const match = majorMinorElement.exec(uncommented)
  if (!match || !majorMinorValue.test(match[1])) {
    fail(
      `the DmAuthMajorMinorVersion element in ${JSON.stringify(propsFilePath)} must hold <digits>.<digits>, ` +
        `found ${JSON.stringify(match ? match[1] : 'an element with attributes or no closing tag')}`,
    )
  }

  return match[1]
}

const args = process.argv.slice(2)
if (args.length !== 3) {
  fail(`expected 3 arguments (<props file> <first-parent commit count> <commit sha>), got ${args.length}`)
}

const [propsFilePath, commitCount, commitSha] = args
if (!commitCountValue.test(commitCount)) {
  fail(`the first-parent commit count ${JSON.stringify(commitCount)} must be digits only`)
}

if (!commitShaValue.test(commitSha)) {
  fail(`the commit sha ${JSON.stringify(commitSha)} must be 7 to 40 lowercase hexadecimal characters`)
}

const majorMinor = readMajorMinor(propsFilePath)

console.log(`${majorMinor}.${commitCount}+${commitSha.slice(0, 7)}`)
