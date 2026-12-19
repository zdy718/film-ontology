# ADR-0005: Development header authentication behind an interface
**Status:** accepted (temporary) · **Context:** spec §25.
**Decision:** Until pilots begin, the API authenticates with an `X-FilmOS-User: <uuid>` header and dev login endpoints. All authorization goes through `IProjectAuthorizer` (membership plus role). Non-members get 404 (non-disclosure). Replacing the authentication with OIDC leaves the authorization code untouched.
**Revisit when:** before any external pilot (release-blocking).
