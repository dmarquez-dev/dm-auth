<!-- frozen: 20261222-1826-dev-server-sign-in, Gate 2 -->

# C1: the return URL on the authorize login redirect

The value DM Auth's API puts in the login page's `returnUrl` query parameter when it needs a sign-in before an authorization, and what the client does with it.

## O1: login redirect of an unauthenticated authorize request

- Request: `GET /connect/authorize?<query>`, valid, with no DM Auth session.
- Response: `302`, `Location: {Client:BaseUrl without a trailing slash}/login?returnUrl=<value>`. `{Client:BaseUrl}` may be empty; the location is then `/login?returnUrl=<value>`.
- `<value>` is one percent-encoded query value. Decoded once, it is `/connect/authorize?<query>`: the request's path and its query string, with the query's own percent-encoding unchanged.
- The decoded value carries no scheme, host, port or fragment, and holds no control character.
- An invalid authorize request is never redirected to the login page; its 400 and 404 answers are unchanged.

## Compatibility

- The API deployed before this change sends the absolute form, `<API origin>/connect/authorize?<query>`. The client accepts both forms.
- The API sends only the relative form.
