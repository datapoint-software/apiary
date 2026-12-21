# Architecture

How Apiary is built and deployed. Decisions not yet made are in [open-decisions.md](open-decisions.md), and the risks these choices bring are in [risks.md](risks.md).

## Technology

- **Backend:** [.NET 10](https://learn.microsoft.com/en-us/dotnet/core/whats-new/dotnet-10/overview) (LTS, supported until November 2028), with ASP.NET Core.
- **Proxy engine:** [YARP](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/servers/yarp/yarp-overview), on Kestrel. YARP handles forwarding, load balancing and health checks; Apiary loads routes into it at runtime.
- **State replication:** [DotNext.Net.Cluster](https://dotnet.github.io/dotNext/features/cluster/index.html), a .NET implementation of the [Raft](https://raft.github.io/) consensus algorithm. Apiary writes the state machine (routes, certificates, locks), not the consensus.
- **Management operations:** [Datapoint.Mediator](https://github.com/datapoint-software/mediator), which we also own and maintain. It's a pre-release (`4.0.0-beta.8` at the time of writing). Each operation is written once, as a command or query, and offered both as an HTTP endpoint and as an MCP tool.
- **Admin interface:** [Angular 22](https://angular.dev/reference/releases), built and served by the .NET backend. Each Angular major version is supported for about 18 months, so plan to upgrade once a year.

Move to the next .NET LTS or Angular major version before the current one leaves support.

## Deployment modes

The same image runs in three ways. The mode is selected by configuration, in the compose file.

| Mode | Replicas | High availability | Root key |
| --- | --- | --- | --- |
| Swarm | 3 or more | Yes | Required |
| One-node Swarm | 1 | No | Required |
| Docker Compose, no Swarm | 1 | No | Generated if missing |

- **One-node Swarm** works like the Swarm mode with `replicas: 1`: a Raft cluster of one, which is its own majority. It can grow to 3 replicas later by adding edge nodes and raising `replicas:`, with no data migration.
- **Docker Compose** (`docker compose up`) runs a single instance, also a Raft cluster of one, with no membership, scaling or Swarm DNS. If no root key is mounted, Apiary generates one on first start (see [Cluster trust](#cluster-trust)). Moving to a Swarm means exporting a backup and restoring it into the new cluster.
- 2 replicas are not supported: they tolerate no more failures than 1, and writes stop if either is down.

The rest of this document describes the Swarm mode, and notes where the other modes differ.

## Deployment

- Apiary is deployed, upgraded and scaled with `docker stack deploy` and a compose file. The only step outside it is creating the root key secret once, before the first deploy (see [Cluster trust](#cluster-trust)).
- Apiary runs as a single Swarm service in `replicated` mode, with `max_replicas_per_node: 1` and a placement constraint on edge nodes marked with a node label. Scaling means changing `replicas:` and redeploying. High availability needs **at least 3 replicas**, and there must be at least as many labeled edge nodes as replicas.
- Rolling updates replace one replica at a time (`parallelism: 1`, `order: stop-first`, since host-mode ports can't be shared on a node) and roll back on failure (`failure_action: rollback`).

  ```yaml
  deploy:
    mode: replicated
    replicas: 3
    placement:
      max_replicas_per_node: 1
      constraints: [node.labels.apiary.edge == true]
    update_config:
      parallelism: 1
      order: stop-first
      failure_action: rollback
  ```

- Ports 80 and 443 (TCP, plus UDP 443 for HTTP/3) are published in [`host` mode](https://docs.docker.com/engine/swarm/services/#publish-a-services-ports-directly-on-the-swarm-node) on the edge nodes, so Apiary sees real client IP addresses. DNS or a load balancer outside the cluster spreads traffic across the edge nodes.
- **Only nodes running a replica accept traffic**, because host-mode ports open only where a replica runs. A load balancer with health checks stops sending traffic to a node by itself. With plain DNS, removing a replica's node must also remove its address from DNS, and records should have a short TTL, otherwise some clients keep trying the old address until their cached record expires.
- The admin port is also published in `host` mode, so it opens only on edge nodes and Apiary sees the admin's real IP. Swarm can't bind a published port to one interface, so it is kept off the internet by the layers described in [Management](#management).
- Apiary uses host publishing mode, not host network mode (`network_mode: host`): the containers stay on the overlay network, so Apiary can still reach services by name. Host network mode isn't supported in any mode (see [Routing](#routing)).
- The Raft port is never published. Replicas reach each other over the overlay network.
- Each replica stores its copy of the state on a local volume on its node.
- One image contains the proxy, the admin API and the built Angular UI. It's published as `datapointsoftware/apiary`, tagged with the bare version (`0.4.0`).
- The root key (see [Cluster trust](#cluster-trust)) is provided as a [Swarm secret](https://docs.docker.com/engine/swarm/secrets/).

## Routing

- Routes (hostname and path to a target) are **stored only in the replicated state**, and change only through the admin UI, its API, MCP, or an apply of a stack file by a pipeline (see [Stacks](#stacks)). Apiary itself never reads service labels.
- A target is any hostname or IP address and port: a Swarm service name, a container name on a shared Docker network, or an application on the host or elsewhere. The same model works in every mode.
- Apiary refuses routes that would reach itself or internal endpoints: its admin, Raft and cluster ports on any address (so a route can't reach another replica's admin interface from inside the allowlist), its public ports on its own addresses and the host gateway, loopback and link-local addresses and known cloud metadata endpoints (e.g. `169.254.169.254`, `fd00:ec2::254`, `100.100.100.200`, also through NAT64 addresses). It checks the IP address each connection actually goes to, not only the route's hostname, so a DNS name that later resolves to one of these is refused too (DNS rebinding).
- **Loopback is always blocked, and host network mode isn't supported.** In a normal container, loopback is the container itself, so blocking it costs nothing. Only with `network_mode: host` would loopback be the server, where software that listens only on `localhost` (databases, admin panels, debug endpoints, sometimes a Docker daemon on TCP) relies on staying private. A single wrong route would make it public. We left it out of the first version because:
  - Adding it later, as an opt-in setting, is a backwards-compatible change. Removing it once deployments depend on it would be a breaking change.
  - Host network mode isn't needed for anything else: host publishing mode already gives Apiary the real client IP, and host network mode would stop Apiary from reaching containers by name.
  - Apps on the host can still be routed, as below, or run in a container on the shared network.

  The cost is that an app that listens only on `127.0.0.1`, and can't be reconfigured or containerized, can't be routed. If that need comes up, revisit this as an opt-in.
- Apps on the same host are reached through the host's address on the Docker network, e.g. `host.docker.internal` (on Linux, add `extra_hosts: ["host.docker.internal:host-gateway"]`). They must listen on an address the container can reach, not only on `127.0.0.1`.
- In Swarm, Apiary and the routed services share one attachable overlay network (e.g. `apiary`). Services join it in their own stack files, and Apiary reaches them by their Swarm service name. With Docker Compose, the shared network is a bridge network instead.
- Apiary doesn't need access to the Docker API. Keep it that way: that access is equivalent to root on the host, or control of the whole cluster for a manager node.
- First-version protocols: HTTP/1.1, HTTP/2, HTTP/3 (QUIC, which needs `libmsquic` in the image) and WebSockets, with HTTP to HTTPS redirects, plus raw TCP and UDP (see [TCP and UDP](#tcp-and-udp)).
- **Routed services get the original `Host`** and `X-Forwarded-For`, `X-Forwarded-Proto` and `X-Forwarded-Host`, as most reverse proxies send them. Apiary replaces any `X-Forwarded-*` headers the client sent, and drops `Forwarded` and other headers services read as the client's address, scheme, port or path (`X-Real-IP`, `True-Client-IP`, `CF-Connecting-IP`, `X-Forwarded-Port`, `X-Original-URL` and others, listed in `ClientHeaders`), so a service can trust them when the request comes from Apiary; from a [trusted proxy](#trusted-proxies), it keeps the chain instead. A service must still be told to trust Apiary, e.g. ASP.NET Core's forwarded headers middleware with Apiary's network in `KnownIPNetworks`.

### Projects

- Every route, stream route, redirect and uploaded certificate belongs to exactly one project. A new cluster starts with one project, "Default".
- Projects organize and filter: per-project overviews, route lists grouped by project, and counts and status per project. They are **not an access boundary**: roles still apply to the whole cluster.
- A project has a name, a one-line description and an icon. A project can only be deleted once it's empty: its routes are moved to another project or deleted first.
- Management actions that list or create these objects take a project, and audit entries record the project of the object they affect.

### Weighted and canary routing

By default a route has a single target group, and none of the following applies. Each feature is opt-in and configured per route, independently of the others:

- **Weights.** A route can send traffic to several target groups by weight (e.g. 90% to `shop-v1`, 10% to `shop-v2`), so a new version can be released gradually. YARP has no weighted policy built in, so Apiary adds one. Each replica applies the weights on its own, so the split is statistical, not exact.
- **Header or cookie selection.** A route can pick a target group by request header or cookie (e.g. `X-Canary: true`), so testers reach the new version on purpose. The header or cookie name and value are set per route.
- **Sticky sessions.** A route can set a cookie that keeps each client on the group it first got (YARP's session affinity), so users don't switch between versions mid-session. The cookie is `apiary_affinity` and lasts an hour. A canary header or cookie wins over it, so testers always reach the canary.

### Compression and caching

- **Compression** (Brotli and gzip) is set per route and **off by default**. Compressing HTTPS responses that mix secrets with text an attacker can influence allows the [BREACH attack](https://www.breachattack.com/), which is why ASP.NET Core disables it for HTTPS unless enabled. Responses that are already compressed (images, archives) are skipped.
- **HSTS** (`Strict-Transport-Security`) is set per route and **off by default**, optionally with `includeSubDomains`. Browsers keep it for a year, for the whole hostname on every port, and turning it off doesn't reach browsers that already have it, so it's turned on deliberately.
- **Caching** is set per route and **off by default**. Apiary caches only what the target allows through `Cache-Control` (`max-age` or `s-maxage`), and never responses to requests with `Authorization` or cookies unless the target explicitly marks them `public`. Responses that set cookies are never cached. The cache runs after the route's checks, so a cached response never bypasses an allowlist, a disabled route or a maintenance window.
- Each replica keeps its own cache in memory. Admins can purge a route's cache, which clears it on every replica.

### Rate limits

- **A rate limit** is set per route and **off by default**: the most requests a minute from each client address, from 1 to 100,000. IPv6 clients are counted per /64 network, since one host usually owns a whole /64 and could otherwise rotate addresses.
- It's a token bucket: a client can spend the whole minute's budget at once, then it refills evenly. Beyond it, clients get a 429 page with `Retry-After`, after the allowlist, disabled and maintenance checks.
- **Each replica counts on its own**, in memory, so a client spread over 3 replicas can make up to 3 times the limit. Sharing the counters would cost a write to the replicated state per request. Counters start over when a replica restarts or the limit changes. They live in a fixed table of 262,144 counters per replica (4 MB), with no memory per client address, so an attacker with many addresses can't grow Apiary's memory. When more clients than that are counted at once, the counter closest to refilled is dropped first, so a client that hit its limit keeps it. The same table counts password tries and the admin port's anonymous requests.
- It needs the real client address: with the host-mode ports in `deploy/stack.yaml`, Apiary sees it. Behind a load balancer or CDN, add it as a [trusted proxy](#trusted-proxies). Behind Swarm's ingress network, or a proxy that isn't trusted, every client shares that proxy's address and one budget, so leave limits off there.
- Stream routes have no rate limit; they cap open connections per address instead.

### Request size and timeouts

- **Every route has a request size limit**, so a client can't stream an unbounded upload to a target that didn't expect one. A route uses the **cluster default** unless it sets its own size or **no limit**. The default is 30 MB, ASP.NET Core's own, and Administrators can change it on the All routes page; changing it changes every route that uses it. A route's own size goes from 1 MB to 100 GB, in decimal units, as Docker shows them.
- Apiary sets the limit on each request after matching its route and before anything reads the body. A request whose `Content-Length` is too large gets a 413 at once; a chunked one gets it when it crosses the limit. The 413 has no body. The admin and cluster ports keep the 30 MB default.
- Bodies are streamed to the target, not buffered, so a large or unlimited upload costs Apiary bandwidth, not memory. Rate limits count requests, not bytes, so they don't limit upload size; see [risks.md](risks.md).
- **A route's timeout** (1 to 3600 seconds, 30 by default) is how long the request may go without any data moving in either direction (YARP's activity timeout), not how long it may take in total. A long upload that keeps sending isn't cut off; a target that takes longer than the timeout to answer after the last byte is.

### Redirects

- **A redirect sends a hostname, or a path on it, to another address**, with a 308 (the default), 307, 301 or 302. Like routes, redirects belong to a project and are replicated state.
- **A redirect at a path** answers that path and everything under it, on segment boundaries (`/old` and `/old/page`, not `/older`), before any route of the hostname, so part of a site can move while the rest keeps reaching its routes. When several match, the longest path wins; a redirect of the whole hostname is the one at `/`. Paths match regardless of case, like route paths, so `/Old/page` is redirected too.
- **A hostname with routes can't be redirected as a whole** (`redirect.routeExists`), and a redirect can't hide a route: a redirect at a route's path or above it, other than `/`, is refused, and so is a route at or under a redirect's path. Paths under `/.well-known/acme-challenge` can't be redirected, so certificates keep renewing.
- **The target** is a full `http://` or `https://` address. A redirect at a path can also send visitors to a path on the same hostname, such as `/new`: Apiary sends it as a relative `Location` ([RFC 9110 §10.2.2](https://www.rfc-editor.org/rfc/rfc9110#section-10.2.2)), so the browser keeps the scheme and hostname it used. A target that starts with `//` or `\` names another site and is refused. A target on the same hostname, at the redirect's path or under it, is a loop and is refused too.
- **Keeping the path** (on by default) adds what follows the redirected path, then the query, to the target: from `/old` to `/new`, `/old/page?a=1` goes to `/new/page?a=1`.
- Redirects run after HTTPS and before a route's allowlist, maintenance window, rate limit and password. A hostname that only has redirects gets an automatic certificate, so HTTPS visitors are redirected too.

### Trusted proxies

Some deployments put a load balancer, a CDN or WAF, or another reverse proxy in front of Apiary. Without more, every visitor would arrive with that proxy's address, and Apiary would replace the `X-Forwarded-For` it sent.

- **Administrators list trusted proxies** on the Trusted proxies page under Cluster: up to 100 addresses or ranges, IPv4 or IPv6, each with an optional note of up to 100 characters. The list is replicated state, empty by default, and each change is in the audit log. Other roles see it read-only. `0.0.0.0/0` and `::/0` are refused, since trusting every address turns every allowlist off; public ranges are allowed with a warning.
- **For a connection from a trusted proxy**, Apiary reads `X-Forwarded-For` from the right, skips addresses that are trusted too, and takes the first one that isn't as the client's address. If the header is missing, has more than 20 addresses or anything that isn't an address, Apiary uses the proxy's own address instead.
- **The scheme comes from `X-Forwarded-Proto`**: the value for the same hop when the proxies add one each, or the only value when they replace it. Only `http` and `https` count; anything else is ignored. So HTTPS redirects, HSTS, password-protected routes and the `Secure` flag on cookies work behind a proxy that ends TLS.
- Routes then use that address and scheme everywhere: allowlists, rate limits, password tries, HTTPS and the access log. **The admin port never does**: its allowlist and rate limit keep checking the connection's own address.
- **Headers sent on:** the target gets the chain the proxy sent with the proxy's address added to the end, and the headers in `ClientHeaders` (such as `X-Real-IP` and `CF-Connecting-IP`) and `Forwarded` as the proxy sent them. `X-Forwarded-Host` is always Apiary's own, since `Host` chooses the route and certificate. Connections from anywhere else are handled as before: their forwarded headers are replaced or dropped.
- **Last request** for each entry is the latest on any replica, kept in memory: a range quiet for a day gets a warning, since a provider that changes its ranges would otherwise leave its new ones untrusted.
- Swarm's ingress routing mesh sends no header, so there's nothing to trust: use host-mode ports there. TCP and UDP stream routes don't use trusted proxies; the [PROXY protocol](https://www.haproxy.org/download/2.9/doc/proxy-protocol.txt) would be their equivalent.

### Password-protected routes

- A route can **ask visitors for a shared password** before they reach the site, for demos and previews that aren't ready to be public. It's **off by default**. Everyone shares the same password, so it doesn't tell people apart: it's not a replacement for the site's own sign-in.
- Visitors type it on a page Apiary shows. Apiary then sets a cookie for the route (`__Host-apiary-pass-<route id>`, `Secure`, `HttpOnly`, `SameSite=Lax`) for 1, 7 or 30 days, signed with HMAC-SHA256 under a random key kept with the route in the replicated state, so every replica accepts it. A new password gets a new key, which signs everyone out.
- A route can also have a **sign-in link** (`?apiary-key=<key>`). It opens a page with a Continue button rather than signing in at once, so link previews and mail scanners don't use it up or sign in; Continue sets the cookie and redirects to the same address without the key.
- The state keeps only a PBKDF2 hash of the password and a SHA-256 hash of the link key, and the API never returns either; the admin UI generates them and shows them once. Each address gets 5 tries every 5 minutes on each replica.
- The check runs after the allowlist, disabled, maintenance and rate-limit checks, and before the cache. Apiary strips its cookie from requests before they reach the site, and drops any cookie the site tries to set under that name. It needs HTTPS: over plain HTTP, visitors are redirected, or told to wait until the certificate is ready.
- Stream routes can't have a password.

### Visitor pages

- When Apiary answers instead of a site (404 for an unknown address, 403, 429, 503 for a disabled route or a starting replica, maintenance, password and sign-in link, and a blocked request), it shows a small page with no scripts and a strict `Content-Security-Policy`. The only exception is the challenge page of [Under attack](#blocked-requests), whose one script is allowed by its hash.
- Pages can carry a **brand**: a logo (PNG, WebP or SVG, up to 100 KB), a name, an accent color for buttons and a contact line. The cluster has a default brand, and a project can have its own, for a project per client: a route's maintenance, password and sign-in link pages use its project's brand, and every other page uses the cluster's. Button text is white or near-black, whichever contrasts more with the accent.
- Logos are kept in the replicated state and shown only through `<img>` as a `data:` URI, so a script inside an SVG never runs. The admin interface checks each logo's bytes match its type.
- Every page ends with the Datapoint logo and "Powered by Apiary". Setting `Apiary__VisitorPages__ShowPoweredBy` to `false` hides them.

### TCP and UDP

- A stream route forwards raw TCP or UDP from a port on the edge nodes to a target host and port, for traffic that isn't HTTP (e.g. databases, SMTP, MQTT, game servers). YARP doesn't do this, so it's Apiary's own code.
- Swarm ports can only be published in the compose file, not at runtime. So the compose file publishes a **range of ports** in `host` mode for stream routes (e.g. `10000-10099`, TCP and UDP), and each stream route takes a port from that range. Widening the range means redeploying.
- TCP routes are chosen by port. A TCP route can also choose by TLS server name (SNI) without decrypting (TLS passthrough), so several TLS services can share one port. UDP routes are chosen by port only, with a configurable idle timeout for each client's session.
- An open TCP connection or UDP session stays on the replica that accepted it. If that replica stops, the client must reconnect.
- In the first version, any port other than Apiary's own can be used, and the Stream routes page shows the line to add to the stack file for each new port.
- Like HTTP routes, a stream route can be limited to allowed addresses, checked against each connection's own source address, and disabled without deleting it.

### Stacks

Teams that keep their Swarm in Git can declare a service's routes next to the service, as `apiary.*` labels in its stack file, so a new service or a changed route goes through the same commit, review and pipeline as the service.

- **Apiary never reads Docker.** The pipeline that deploys the stack runs `apiary apply` from Apiary's image right after `docker stack deploy`. The command parses the stack file and sends what its labels declare to the admin API. Apiary doesn't need access to the Docker API for this, and the pipeline already has the rights to deploy.
- **Labels** go under `deploy.labels` of each service and name each route, so a service can have several: `apiary.route.<name>.host`, `.port`, `.path` and the route's other settings, `apiary.redirect.<name>.from`, `.path` and `.to`, `apiary.stream.<name>.protocol` and `.listen`, and `apiary.project`. The target is the service itself, as `<stack>_<service>`.
- **Never from labels:** passwords, sign-in links, certificates, allowlists, users and keys. Anyone who can run `docker service inspect` reads labels.
- **An apply is one write.** One action, `stacks.apply`, takes the stack's name and everything it declares, and in one Raft entry adds, changes and removes the stack's routes, stream routes and redirects, creating the project if it's named and missing. It's validated like the same changes made in the UI, all or nothing. A dry run (`--dry-run`) returns the plan without saving it, for merge requests.
- **The file is the source.** Routes of a stack that are missing from its file are removed by the next apply. An apply that would remove everything a stack declares is refused (`stack.removesEverything`) unless it's run with `--allow-removing-all`, since it usually means the wrong file or labels that went missing. Stacks can share a hostname on different paths, such as one at `/` and another at `/docs`. An apply is refused (`route.hostInUse`) rather than taking something over when it declares a route at a hostname and path that a route outside the stack already has, a route that a redirect outside the stack would answer first, or a redirect that would answer before a route outside the stack.
- **Fields set by labels are locked** in the UI, the API and MCP (`route.declaredInStack`). Fields the labels leave out stay editable. Disabling a route and maintenance windows always stay available, so a broken site can still be taken offline. A label added later overwrites a value changed in the UI, and the plan says so; a label removed leaves the field editable with its last value. A stack's routes can't be detached into ordinary routes in the first version: remove the labels and apply instead.
- **Stacks.** A stack exists in Apiary from its first apply, or earlier when an Administrator adds it, which also creates its first pipeline token. Each stack keeps only its last plan; every apply is in the audit log with its counts and commit. Removing a stack, after `docker stack rm`, deletes everything it declared and revokes its tokens. Adding and removing stacks is for Administrators.
- **The pipeline runs inside the network.** `apiary apply` calls the admin port, which is never reachable from the internet (see [Management](#management)), so the pipeline needs a runner inside the network, such as a self-hosted GitLab runner, like the people who use the UI.
- **The command.** `apiary apply <stack file> --stack <name> --server <admin url>`, with the token in `APIARY_TOKEN`; `APIARY_SERVER` can stand in for `--server`. The admin port's certificate is self-signed unless an uploaded one replaces it, so the command takes its SHA-256 fingerprint with `--certificate-sha256` or `APIARY_CERTIFICATE_SHA256` and then accepts only that certificate; without it, the certificate must be trusted by the container. It exits with 0 when the apply (or dry run) succeeds, 1 when Apiary refuses it or can't be reached, and 2 when the options or the stack file are wrong, before anything is sent.
- **Without quorum**, an apply fails with `cluster.noQuorum` like any other write, and the command exits with an error so the job fails visibly. Apiary can't record it, so only the pipeline log shows it. Replicas keep serving the last routes.
- **Commit and pipeline.** The command reports the commit and a link to the pipeline run, which Apiary shows with the apply. It finds them in the CI system's variables:

  | CI system | Detected by | Commit | Pipeline link |
  | --- | --- | --- | --- |
  | GitLab | `GITLAB_CI=true` | `CI_COMMIT_SHA` | `CI_PIPELINE_URL` |
  | GitHub Actions | `GITHUB_ACTIONS=true` | `GITHUB_SHA` | `GITHUB_SERVER_URL`, `GITHUB_REPOSITORY` and `GITHUB_RUN_ID` |
  | Jenkins | `JENKINS_URL` | `GIT_COMMIT` | `BUILD_URL` |
  | Azure Pipelines | `TF_BUILD=True` | `BUILD_SOURCEVERSION` | `SYSTEM_COLLECTIONURI`, `SYSTEM_TEAMPROJECT` and `BUILD_BUILDID` |

  `--commit` and `--pipeline-url`, or `APIARY_COMMIT` and `APIARY_PIPELINE_URL`, set them for other systems and win over what it detects. Run in a container, the command only sees variables passed to it, e.g. `docker run -e APIARY_TOKEN -e CI_COMMIT_SHA -e CI_PIPELINE_URL …`. When it finds neither, the apply still goes ahead, the log warns, and Apiary shows the apply without them: they're information, not a check. The names above must be checked against each CI system's documentation when the command is built.
- **They're reported, not verified.** Whoever holds the token can send any commit or link, so Apiary accepts only `https` links (never `javascript:` or other schemes), shows them as reported by the pipeline, and relies on the audit entry, which names the token, for who applied.

## Protection

Automated and AI-assisted attacks find every hostname in certificate transparency logs within hours, then scan for leaked files and admin panels, spray passwords from rotating addresses and try exploits for vulnerabilities published days before. Protection checks every request before it reaches its app, so each app is protected without its team being security experts. It slows down and stops automated attacks; it doesn't stop a determined, targeted attacker or a volumetric DDoS, and apps still need patching. Everything is built into Apiary under its license, with no new dependency and no data file shipped in the image.

### Levels and modes

- **Protection is on by default**, unlike other route features, at one of four levels: **Off**, **Basic** (hides server details, blocks leaked files, unsafe methods, attack tools and known exploits; never blocks a real visitor), **Standard** (the default: Basic, plus bans for scanners and password guessing, and safe security headers), and **Strict** (Standard, plus limits per address, scripted clients, AI crawlers and fake search bots blocked, frame, cookie and error hardening, and injection checks; for sites only browsers visit). What each turns on is in `ProtectionCatalog` and on the What each level does page.
- **Levels cascade:** the cluster has a level (Administrators set it), a project has its own or follows the cluster, and a route has its own or follows its project. Operators set project and route levels, including Off, which is audited and flagged on the route, the project and the Protection page. Stack labels (`apiary.route.<name>.protection`) can set Basic, Standard or Strict, never Off, exceptions or extras, so a pipeline token can't turn protection off.
- **Mode:** each scope **enforces** (blocks) or **monitors** (logs what it would block, with the same checks, and never bans), cascading like the level.
- **Under attack** raises a scope, for 1, 6 or 24 hours, to Strict plus the challenge page, datacenter networks blocked and tighter limits (120 requests a minute and 10 at once per address). It ends by itself, and doesn't raise routes set to Off. Without a majority, it can't be saved like any change, so `apiary protection under-attack --hours <n>` inside a container turns it on for that replica only, until it ends, the replica restarts or `--end` is run; it's logged, not audited.
- **Single protections** can be turned on or off on one route, with an optional note, over its level.
- **Exceptions** let a route skip one protection, one rule, or all of them, for a path prefix or for up to 100 addresses and ranges, such as an uptime monitor or a penetration test. They're added from a security event with Allow this, or by hand, with a note saying why.
- **Upgrades:** a cluster upgraded from a version without protection starts in monitor mode at Standard, so the upgrade never blocks what it didn't before. The leader records when it upgraded, and the Overview, Protection and Security events pages show a banner with what would have been blocked since, and Turn on protection. Routes created after the upgrade enforce at once. A new cluster enforces Standard from the start.

### What's checked, in order

- **Connections, at every level, even Off:** Kestrel's limits for header time (10 s), the slowest upload and download (240 bytes a second after 5 s), HTTP/2 and HTTP/3 streams per connection (100) and request headers (32 KB), connections per address (200, IPv6 per /64), TLS 1.2 and 1.3 only (or 1.3 only), and handshakes for hostnames without a route closed without a certificate. Administrators change them on the Protection page; new connections use them. Kestrel's own limit on HTTP/2 stream resets (Rapid Reset) isn't changeable. Requests with encoded slashes or backslashes, `..` segments, null bytes or invalid UTF-8 in the path are refused with 400 before routing, so they can't get past path routes, exceptions and rules.
- **The deny list and bans,** for every route, even Off: Administrators add addresses and ranges with a note and an optional end date; bans come from the checks below or by hand (Operators), for an address, a /24 or a /64.
- **Then, by level,** stopping at the first match: method and HTTP version, sensitive files and honeypot paths, the user agent (attack tools, scripted clients, AI crawlers, fake search bots, checked by reverse DNS in the background), exploit signatures in the path, query and headers (never bodies), rules, the injection check (Strict), requests and concurrent requests per address and per TLS fingerprint (Strict and Under attack), and the challenge (Under attack).
- **After the response:** 404 bursts (30 in a minute) and honeypot paths ban scanners; failed sign-ins (401 and 403 on login paths, more than 20 in 5 minutes per address or per /24) ban password guessing. A ban lasts 15 minutes, then 1 hour, then 24 hours for the same address within a day.
- **Response hardening** (`OnStarting`): hides `Server`, `X-Powered-By` and similar headers; adds `X-Content-Type-Options` and `Referrer-Policy` (Standard), and `frame-ancestors 'self'`, `Cross-Origin-Opener-Policy` and missing cookie flags (Strict) only when the app sends none; Strict also replaces 5xx bodies with Apiary's page.
- **Extras on a route,** at any level, even Off, since each needs a setting: countries (allow or block, from a country file Administrators mount), datacenter networks (from an address list of that kind), sign in first (single sign-on in front of the route), client certificates (from the route's own certificate authority), only these paths, a Content Security Policy, and JSON limits (depth and size, read into memory before forwarding).
- **Rules** are Administrators' own conditions (method, path prefix or regular expression, a header that contains a value), for the cluster or a project, that block, ban, or show the challenge, optionally only logging, with an optional end date. Regular expressions use `RegexOptions.NonBacktracking`, so a crafted request can't make them slow; lookarounds and backreferences are refused, and there are at most 200 rules.
- **Address lists** are URLs Administrators add, downloaded by every replica every 6 hours (https only, at most 10 MB and 500,000 entries), whose addresses are flagged, blocked on every route, or used as datacenter networks. Apiary ships none: each is under its own terms, which the Administrator accepts by adding it.
- **Countries** come from a MaxMind DB file (`.mmdb`, such as DB-IP Lite, CC-BY) mounted into every container, set with `Apiary__Protection__CountryFile`, and read by Apiary's own reader. Apiary ships none. It's read once into memory at the first lookup; without it, country rules let every request through and count one error in `apiary.protection.errors`. With Allow, addresses the file doesn't know are refused, except private and loopback ones; with Block, they pass. Security events carry the country when the file is there.
- **Sign in first** sends browsers (`GET` with `Accept: text/html`) to `/.apiary/sign-in` on the route's own hostname, which runs the cluster's single sign-on (authorization code with PKCE) with `https://<hostname>/.apiary/sign-in/callback` as the redirect URI, so each such hostname must be registered with the identity provider. Other requests get a 401 page. After sign-in, a cookie (`__Host-apiary-sso-<route>`, HMAC with the route's own key) holds the email, name and at most 20 groups, only those the route allows when it lists any; it's checked on every request, so removing a group from the route takes effect at once, and it never reaches the app. A sign-in counts for 1 hour. After that, a browser's next page goes back to the identity provider with `prompt=none`: while the person is still signed in there, they come straight back with fresh groups and see nothing; once they're removed, disabled or signed out, the provider answers `login_required` (or similar) and Apiary asks them to sign in. So a change at the identity provider takes effect within the hour. For a change that can't wait, Operators can sign everyone out of a route (`protection.sign-out-route`, audited): it replaces the route's cookie key, so every cookie stops working at once. The browser keeps the expired cookie for 7 days only so Apiary knows to try silently first. Requests that aren't pages (an app's own `fetch` calls, for example) can't follow the provider's redirects, so they get the 401 page once the hour is up, until the next page load signs in again. People outside the route's groups get a 403 page. When the route sends the identity, the app gets `X-Apiary-User-Email`, `X-Apiary-User-Name` and `X-Apiary-User-Groups` (comma-separated), with characters outside printable ASCII, `%` and `,` percent-encoded as UTF-8. Apiary removes these headers from every request it forwards, whether a route signs in or not, so a visitor can't send them.
- **Client certificates:** the TLS handshake asks for a certificate only on hostnames with a route that needs one, and on Linux names the authorities those routes accept, so browsers offer only certificates they issued instead of every one the visitor has (other platforms ask without names, which only affects the picker); the request is then checked against the route's certificate authority (chain, client-authentication use, dates, no online revocation check) and refused with a 403 page without one. The subject can be passed to the app in a header the route names, which Apiary otherwise removes.
- **JSON limits** apply to requests whose `Content-Type` is `application/json` or ends in `+json`: bodies over the size get 413 before or while being read, and bodies nested deeper than the limit get 400. Bodies that aren't valid JSON are left to the app.
- **Unknown hostnames:** by default the handshake closes without a certificate. Set to the 404 page, Apiary answers with a self-signed certificate (`CN=Apiary`), but never for a hostname that has a route or a redirect still waiting for its certificate.
- **Stream routes** check the deny list, bans and blocking address lists on each connection.

### Blocked requests

- **Blocked** requests get a 403 visitor page with a reference (`ap-` and 5 hex digits) the visitor can quote; an Operator finds it in Security events. Clients that don't ask for HTML get an empty 403. Banned addresses get the page without the logo, so a flood can't make Apiary send logos. Sensitive files get a 404, so their presence isn't confirmed.
- **The challenge page** is the only visitor page with a script: an in-house proof of work (SHA-256 with a few leading zero bits), allowed by its hash in the page's `Content-Security-Policy`. Solved, it sets a cookie signed with a key derived from the cluster's secret, for a day, so every replica accepts it. Without JavaScript, a Continue button passes after a wait. Only page loads (`GET` with `Accept: text/html`) are challenged, never API calls.

### Events, bans and performance

- **Security events** (blocked, would block, allowed by an exception, challenged) are kept in memory on each replica for 24 hours, grouped by address, reason, route and minute with a count (at most 100,000 groups), and written to standard output as JSON lines. The Security events page merges every replica's. Fields that come from the visitor, such as the path and user agent, are marked as such in the API and MCP results, since they can carry text written to mislead agents.
- **Bans are replicated state,** written in batches: at most one entry every 2 seconds per replica, with at most 500 bans each, and at most 100,000 bans, dropping those that end soonest. Without a majority, a replica keeps its bans locally until it can write them. Automatic bans aren't audited; they're security events. Bans by hand are.
- **Requests pay for checks, not for changes:** each replica compiles a plan per route when the state changes (levels, overrides, exceptions and rules resolved), and a request reads it. An ordinary request allocates nothing; counters live in fixed tables, so memory doesn't grow with attackers (about 60 MB per replica in all). A check that throws lets the request through and counts `apiary.protection.errors`. Measured costs and the design rules behind them are in the review notes.
- **Metrics:** `apiary.protection.requests` by result, reason and route; `apiary.protection.bans`; `apiary.protection.errors`.

## Replicated state

- Replicas form a Raft cluster, finding each other through Swarm's DNS (`tasks.<service>`).
- **Voters and followers.** Some replicas vote and the rest are non-voting followers: they receive the state and serve traffic, but don't slow down writes. Raft needs a majority of voters to accept writes, so 3 voters tolerate one down and 5 tolerate two.
- **Voter count.** Admins configure a target of 3 or 5 voters. The actual number is the largest odd number no greater than both the target and the number of replicas: 1 replica gives 1 voter, 2 replicas give 1 voter and 1 follower, 3 or 4 replicas give 3 voters. An odd count is always at least as safe as the even count above it: 2 voters stop writes if either fails, while 1 voter and 1 follower only stop if the voter fails.
- **Replica identity.** A replica generates a random member ID the first time it starts with an empty volume, and stores it next to the state. The ID is part of the data: a replica whose volume is lost or wiped always joins as a new member, never under its old ID. This rules out a known Raft pitfall, where a member that lost its data but kept its ID helps form a majority that lacks committed changes, and those changes are lost. The UI and logs show each member's node name next to its ID (e.g. `edge-2 (a3f9…)`).
- **Replacing voters.** When a voter leaves (it was stopped, or it has been missing longer than a configurable timeout), a follower is promoted in its place if there is one. A voter that is briefly unreachable, e.g. during a network blip, isn't replaced, so membership doesn't churn. A missing member is removed straight away, without waiting for the timeout, when a new member starts on the same node: Swarm runs at most one replica per node, so the old one can't still be running there.
- **Membership is configurable.** In *automatic* mode, replicas that appear in Swarm DNS join, and ones that leave or stay missing past the timeout are removed, so the cluster scales with the edge nodes. In *manual* mode, new replicas wait until an admin approves them (UI or MCP), and admins remove dead ones. In both modes a replica must prove it's genuine (see [Cluster trust](#cluster-trust)) before it can join.
- **Writes go to the leader.** A command that changes state and reaches another replica is forwarded to the Raft leader, which returns the result. Callers never need to know which replica leads (see [Writes](#writes)).
- The state holds projects, routes, stacks with their last plan, admin users and their roles, OAuth clients and tokens, pipeline tokens, the audit log, automatic and uploaded certificates and their private keys, the ACME account key, DNS providers and their credentials, pending challenge tokens and DNS records, and locks.
- **Replicas leave cleanly.** When Swarm stops a replica (scale-down, rolling update or node drain), it hands off leadership if it leads, and a voter steps down so a follower can be promoted, within `stop_grace_period`. Apiary refuses to step down a voter if that would leave fewer voters than a majority needs.
- **Healthy means caught up, once.** A replica's health check passes only once it has joined the cluster and received the state, so Swarm waits for it before stopping the next replica in a rolling update. After that it stays healthy as long as the process responds, even if it falls behind for a while (see [Observability](#observability)).
- Every replica keeps proxying with its last known routes and certificates even without a majority. Only writes stop, such as route and user changes and certificate renewals.
- **Backups are on demand.** Admins export an encrypted snapshot of the state through the UI or MCP. A restore rebuilds a new cluster from it.

### Writes

Every change is a Datapoint.Mediator command, applied through a transaction behavior in Apiary that implements the library's `ITransactionContext`. The library needs no changes: its abstractions don't depend on EF Core.

- **Commands are forwarded, not HTTP requests.** On a follower, the behavior sends the action name, its JSON arguments, the signed-in user and their IP address to the leader over the replicas' mutual TLS. Forwarding the HTTP request instead would hide the admin's IP address from the allowlist and audit log, and break MCP sessions on every leadership change.
- **The leader decides.** It runs authorization, validation and the handler against the latest state, so a user who was just demoted is refused.
- **One entry per command.** The command's changes and its audit entry are appended as a single Raft entry, so a change is never saved without its audit record. The caller gets its result once the entry is saved by a majority.
- **Queries run locally**, on whichever replica receives them.
- **Safe retries.** Each forwarded command carries a unique request ID. The leader remembers recently applied IDs and their results. When a leader fails before replying, the follower retries with the same ID against the new leader, which returns the stored result if the command was already applied, instead of applying it twice. Callers see "unknown" only if no leader returns before a timeout.
- **It lives in Apiary.** Leader forwarding is specific to Apiary's design. Reusable parts, such as request-ID deduplication, can move into Datapoint.Mediator if another project needs them.

### Forced recovery

If most voters are lost for good, writes can never resume. A forced recovery makes a surviving replica the only voter of a new cluster, like Swarm's `docker swarm init --force-new-cluster`. The survivor may lack the last few changes, which only a majority had. That is mostly harmless (a route to redo, a certificate renewed again), except for removed users, downgraded roles and revoked tokens: losing one of those gives back access that was taken away. The safeguards are built around that:

1. **Never automatic.** An Administrator starts it from the recovery wizard on the Replicas page, which the UI offers only while the cluster has no majority, and confirms it with their password and authenticator code. It isn't offered to agents. The same recovery stays available as a one-time command inside a surviving container (`docker exec <container> apiary recover --force`), for when no Administrator can sign in. A replica that restarted after the majority was lost never becomes ready, so its admin interface answers nothing but this command, which works on it all the same. Neither is a configuration setting, so it can't be left on by mistake and repeated on every restart.
2. **The most up-to-date survivor.** If several replicas survive, the command shows how far behind each one is and recovers from the most recent.
3. **Only without a majority anywhere.** A replica cut off from others that still have a majority refuses, because recovering it would replace their cluster. It should be restarted so it rejoins them instead.
4. **What may be lost is shown first.** The command shows the time of the survivor's last change and asks for confirmation.
5. **All sign-ins and tokens are revoked.** Every session and OAuth token is invalidated, so nobody keeps access through a lost revocation without signing in again. The command also lists users and roles for review.
6. **Old replicas are kept out.** The recovered cluster gets a new identity. A lost replica that comes back with its old state is refused, and must start empty and rejoin.
7. **It's audited.** The recovery is the first audit entry of the new cluster.

## Cluster trust

Security steps that admins have to remember get skipped, so Apiary rotates everything it can by itself, and leaves admins a single, familiar step for the rest.

### The root key

- Operators create one Swarm secret, once, before the first deploy: the **root key**, a random value that Apiary generates:

  ```bash
  (umask 077 && docker run --rm datapointsoftware/apiary:<version> secrets init > apiary_root_key_1)
  docker secret create apiary_root_key_1 apiary_root_key_1
  ```

  Then copy the file into the organization's secret store (e.g. a password manager or Vault) and delete it. Swarm keeps the key encrypted and never shows it again, and without a copy, losing the Swarm (all its managers) means losing every backup, which can only be restored with the root key it was made with. Keep the key apart from the backups: together, they reveal everything in them. The compose file references the secret with `external: true`.
- From the root key, Apiary derives the key that protects the state at rest, and the credential a brand-new replica uses to prove it's genuine when it first joins.
- Swarm mounts the secret into every Apiary task, including new ones, so replicas can join automatically and nothing else on the network can.
- The root key is kept apart from the volume holding the state, so a copy of a node's disk doesn't expose certificate private keys. This is why Apiary doesn't generate its own root key in Swarm, even on one node.
- **With Docker Compose**, operators can mount a root key made with `secrets init` through a Compose `secrets: file:` entry. If none is mounted, Apiary generates one on first start into its own directory, separate from the state volume, and logs a warning.

### What rotates automatically

| What | When | Who |
| --- | --- | --- |
| Replica certificates | Every time a replica starts | Apiary |
| The cluster certificate authority (CA) | Well before it expires | Apiary |
| Data encryption keys | On a schedule | Apiary |
| The root key | Only after a suspected compromise | An admin, in one deploy |

- **The cluster CA lives in the replicated state**, encrypted, not in the Swarm secret. Replicas authenticate each other over mutual TLS with short-lived certificates from it. When the CA nears expiry, the leader creates a new one; replicas trust both until every replica has a certificate from the new one, then the old one is dropped.
- **Envelope encryption.** The state is encrypted with data keys, and only the data keys are encrypted with the key derived from the root key. Replacing a data key or the root key then re-encrypts a few small keys, not the whole state.

### Rotating the root key

Three steps, all at once, with nothing to remember in between:

1. If the secret store doesn't have the current key yet, save it from a node running a replica: `docker cp <apiary container>:/run/secrets/apiary_root_key - | tar -xO`. Once every replica is on the new key, it can't be read back anymore.
2. Create the new key as above (e.g. `apiary_root_key_2`), copy it into the secret store and delete the file.
3. Change the secret's name in the compose file and run `docker stack deploy`.

During the rolling update, each restarted replica rejoins with the certificate it already has, so it doesn't need the old root key. It re-protects its data with the new key and reports that to the cluster, which then also accepts the new key from brand-new replicas. Once every replica runs the new key, Apiary forgets the old one by itself. The admin UI shows the progress (e.g. "2 of 3 replicas on the new key") and warns if it stalls. Afterwards, remove the old Swarm secret and export a new backup. Keep the old key in the secret store for as long as backups made with it are kept: they can only be restored with it.

Connected agents must connect again, during the update or after it: their client registrations, codes and tokens are sealed with a key derived from the root key, so a replica on the other key refuses them. The same goes for a restore into a cluster with another root key.

## Certificates

- **Each automatic certificate says how Let's Encrypt checks it**, with no fallback from one to the other, since every failed check counts against its limits:
  - [HTTP-01](https://letsencrypt.org/docs/challenge-types/#http-01-challenge), the default. A challenge request can arrive at any edge node (Let's Encrypt validates from several places at once), so every replica answers it from the replicated state. A replica that doesn't have the token yet, e.g. because it's catching up, asks the leader before answering, so a lagging replica doesn't fail the validation.
  - [DNS-01](https://letsencrypt.org/docs/challenge-types/#dns-01-challenge), through a **DNS provider**. The replica holding the certificate's lock writes a TXT record at `_acme-challenge.<host>`, waits until every authoritative name server for the zone shows it, and only then asks Let's Encrypt to validate, so slow propagation doesn't use an attempt (`dns.notPropagated`). The records written are in the replicated state, so another replica removes them if the one holding the lock stops. DNS-01 is how Apiary gets wildcard certificates, certificates for internal hostnames and for edge nodes with port 80 closed, and certificates before a hostname's DNS points at Apiary.
- **DNS providers.** Administrators add them on the DNS providers page: RFC 2136 (TSIG-signed dynamic updates to the organization's own DNS server), Hetzner (through the Hetzner Cloud API), Cloudflare, Azure DNS and Route 53, each behind `IDnsProviderClient`. Apiary uses no DNS library or cloud SDK for them: it builds DNS messages, TSIG signatures and AWS Signature Version 4 itself, so no third-party package handles these credentials. A provider lists the domains it proves, each a zone the provider holds; where domains nest, the narrowest one is suggested, and one domain can have only one provider. Its credentials are secrets, kept like private keys: write-only in the UI, never logged, and never offered over MCP. A provider can write its records in a **separate challenge zone** instead of the domain's own, with a CNAME from each `_acme-challenge` name, so its credentials can't change any other record (recommended). Saving a provider, or Test, writes and removes a record under `_apiary-test` without calling Let's Encrypt. Operators choose a provider for a certificate; they never see its credentials.
- One replica at a time requests or renews a given certificate, holding a lock in the replicated state, so replicas don't race into [Let's Encrypt's rate limits](https://letsencrypt.org/docs/rate-limits/).
- **Failed requests are retried later**, after 5 minutes, then 15, then an hour, then every 6 hours, and "Renew now" waits until then: repeated failures that reach Let's Encrypt count against its limits. A failure that never reached it (`acme.unreachable`, such as a network problem or an outage) costs nothing there, so it's retried every 5 minutes and can be renewed by hand at once.
- **Uploaded certificates.** Admins can also upload their own certificates (a PEM certificate chain and private key), e.g. wildcard certificates or certificates from an internal CA. Apiary checks that the key matches the certificate, that the chain is complete and that it hasn't expired, and stores the private key encrypted like any other. Uploaded certificates aren't renewed automatically, so Apiary warns before they expire.
- Each route either uses its own automatic certificate or names another one: an uploaded one, or a wildcard Apiary renews. A certificate covering a hostname doesn't silently replace the one it uses; the route says which. Operators request wildcards on the Certificates page, which offers to switch the hostnames they cover, one hostname at a time, since SNI picks one certificate per hostname.
- Kestrel picks the certificate for each connection by hostname (SNI), from the routes' choices.

## Management

Administrators manage and query Apiary in two ways: through the Angular UI, or through their AI agents over the [Model Context Protocol](https://modelcontextprotocol.io/) (MCP). CI pipelines can also apply a stack file with a pipeline token (see [Stacks](#stacks)).

- Every management operation (e.g. create a route, list certificates) is a Datapoint.Mediator command or query, named with `[Action]`. Each action says which channels offer it: `[Api]` maps it as an HTTP endpoint for the UI and the CLI (`Datapoint.Mediator.AspNetCore`), and `[ModelContextProtocol]` offers it as an MCP tool for agents (`Datapoint.Mediator.ModelContextProtocol`). An action without a channel's attribute fails there like an unknown one, so a new action reaches agents only when someone marks it for them. Both channels get the same validation and authorization.
- Authorization is denied by default: every action needs an authorizer.
- **Agents have the same permissions as the user who connected them.** Datapoint.Mediator marks queries as read-only and commands as possibly destructive (MCP's `readOnlyHint` and `destructiveHint`), so MCP clients that honor these hints ask the user before running a command. Whether they do is up to the client and its settings; Apiary can't enforce or verify it (see [risks.md](risks.md)). The UI lists each user's connected agents, and any of them can be disconnected, revoking its tokens.
- The UI, its HTTP API and the MCP endpoint are all served on the admin port, which must **never be reachable from the internet**. Every replica serves it, so admins can use any edge node. It's protected by three independent layers (defense in depth), so it stays safe if one fails:
  1. **A network firewall outside the hosts** (e.g. a cloud security group or the network's firewall) allows the admin port only from the VPN or internal address ranges. This is the main layer: Docker's iptables rules can't bypass it. Rules in Docker's [`DOCKER-USER` chain](https://docs.docker.com/engine/network/packet-filtering-firewalls/) on each node can add to it, but aren't relied on.
  2. **An allowlist inside Apiary.** The admin listener accepts connections only from configured address ranges, by default the private ranges `10.0.0.0/8`, `172.16.0.0/12`, `192.168.0.0/16` and `fc00::/7`, plus loopback. Configured ranges (`Apiary__AdminAllowlist__0`, `Apiary__AdminAllowlist__1`, …) replace the defaults rather than adding to them, so include loopback if `apiary users create-admin` must still work from inside the container. It checks the connection's own source address and never `X-Forwarded-For` or similar headers, which clients can set to anything.
  3. **Authentication**, for users, agents and pipelines alike.
- **Requests without a session or agent token are rate-limited** on the admin port, per client address (IPv6 per /64 network), on each replica: 300 reads (GET and HEAD) and 30 other requests a minute by default, set with `Apiary__AnonymousReadsPerMinute` and `Apiary__AnonymousWritesPerMinute` (0 turns a limit off). Over the limit, the answer is 429 with `Retry-After`. Static files of the UI aren't counted. This slows down password guessing across accounts, which the per-account throttle doesn't, and floods of anonymous OAuth or setup requests. It relies on Apiary seeing the real client address, as with the host-mode ports in `deploy/stack.yaml`: published through Swarm's ingress network, every client shares the ingress gateway's address and one budget.
- **The admin port is HTTPS from the first start**, so passwords and session cookies are never sent in clear. A new cluster generates a self-signed certificate, shared by every replica through the replicated state, and logs its SHA-256 fingerprint next to the setup address, so the first admin can check it before trusting it. Administrators can replace it from the UI with a certificate their browsers trust.
- With Docker Compose, the admin port can also be bound to one interface (e.g. `"10.0.0.5:9443:9443"`).
- A stricter alternative is not publishing the admin port at all, and reaching it through a VPN container (e.g. WireGuard) on Apiary's network. It costs one more service to run.
- **Sign-in.** Admins sign in either with a local account, stored in the replicated state, or through single sign-on with an OpenID Connect (OIDC) identity provider such as Entra ID or Keycloak.
  - Roles can be mapped from the identity provider's groups, so access is managed there and removed when people leave.
  - Local accounts stay available as a break-glass way in, for when the identity provider is down. That matters because the identity provider may itself be routed through Apiary.
  - For MCP, Apiary stays the OAuth authorization server, and sends users to the identity provider to sign in.
  - Apiary uses the authorization code flow with PKCE, and finds people by the provider's issuer and subject, never by email, so a provider can't take over a local account that happens to share an email.
- **Local accounts** guard the most powerful access, since they are also the break-glass way in. Following [OWASP](https://cheatsheetseries.owasp.org/cheatsheets/Password_Storage_Cheat_Sheet.html) and [NIST SP 800-63B](https://pages.nist.gov/800-63-4/sp800-63b.html):
  - **Password hashing:** PBKDF2-HMAC-SHA512, built into .NET, with OWASP's recommended iteration count (about 210,000). Each hash stores its algorithm and settings, so a stronger algorithm (e.g. Argon2id) can be adopted later by re-hashing each password at its user's next sign-in.
  - **Sessions** end after 15 minutes without activity by default, configurable by Administrators, and after 12 hours in any case. Requests the UI makes on its own, such as refreshing a page in the background, don't count as activity.
  - **Throttling:** each failed sign-in for the same account and IP address adds a growing delay. There is no hard lockout, which would let an attacker lock out the break-glass account on purpose. Delays are kept in memory on each replica, not in the replicated state, so sign-in doesn't depend on a majority. Repeated failures are audited and shown in the UI.
  - **Multi-factor authentication is required** for every local account: an authenticator app code (TOTP), with one-time recovery codes. Passkeys (WebAuthn) may be added later. First-access setup asks the first Administrator to set up MFA before it completes.
  - **Password rules:** at least 15 characters, checked against a built-in list of common passwords. No composition rules (e.g. "one symbol") and no forced periodic changes, which lead to weaker passwords. An optional check against [Have I Been Pwned](https://haveibeenpwned.com/Passwords), off by default, rejects leaked passwords; it sends only the first 5 characters of the password's SHA-1 hash, but it is still an outbound call. Turn it on with `Apiary__CheckBreachedPasswords=true`; if the service can't be reached, the password is accepted and a warning logged.
- **First admin.** A new cluster has no users, so the first person to open the admin UI creates the first Administrator. To keep the window before that small:
  1. Setup is offered only for 15 minutes after Apiary starts with no users. After that it closes, and restarting Apiary reopens it, which already requires control of the deployment.
  2. Completing setup sets a permanent flag in the state, so setup never reopens, even if users are deleted later. Apiary refuses to delete or demote the last Administrator.
  3. Setup is only reachable on the admin port, with its firewall and allowlist, and is the first entry in the audit log, with the source IP address.
  4. On start, Apiary logs where and until when setup is open (e.g. "Waiting for setup at https://edge-1:9443 until 14:35").

  If every Administrator is locked out, `docker exec <container> apiary users create-admin --name <name>` prints a one-time link, valid for about 15 minutes, where the new Administrator sets their password in the browser. Running `docker exec` already requires control of the host, and the action is audited.
- **Roles.** Every user has one role, and every authorizer checks it:

  | Role | Can |
  | --- | --- |
  | Viewer | Read everything except secrets: routes, certificates (without private keys), cluster status, audit log. |
  | Operator | Everything a Viewer can, plus create, change and delete routes and certificates. |
  | Administrator | Everything, including users, roles, DNS providers, cluster membership, backups and restores. |

- **Agents may change protection** (decided on 2026-12-21), since MCP is only reachable from local or trusted networks: levels, modes, exceptions, rules, bans and the deny list are MCP tools like route changes. Security events carry text attackers write, so their tools mark the visitor's fields, and the write tools keep `destructiveHint`; see [risks.md](risks.md).
- **Uploading private keys is UI only.** The certificate upload and check actions have no `[ModelContextProtocol]`, so they aren't MCP tools, so private keys never pass through an AI agent or its model provider. Neither are backups, which hold the whole state, nor the actions only a person should take, such as changing your password or approving another agent.
- **Audit log.** Every action that changes state, and every denied action, is recorded from the start, whether it came from the UI, MCP or a pipeline: when, who (user, and the agent's OAuth client when there is one, or the pipeline token), from which IP address, the action name, the IDs it affected, and whether it succeeded. Arguments are not recorded, since they can contain secrets such as private keys or passwords. Read-only actions aren't recorded by default, to keep the log small.
- The audit log is part of the replicated state, so it's consistent across replicas and included in backups. A change whose audit entry can't be written fails, so nothing changes unrecorded. Entries are kept for a configurable period, 1 year by default, and can also be sent to the logs.
- **Agents authenticate with OAuth**, as the [MCP authorization specification](https://modelcontextprotocol.io/specification/latest/basic/authorization) describes. Apiary is the authorization server: the user signs in through a browser (with a local account or single sign-on) and the agent receives short-lived tokens. We implement only the parts of OAuth the specification needs, without an OAuth server library. That's metadata discovery, dynamic client registration, the authorization code flow with PKCE, refresh tokens that rotate, and revocation. Tokens are stored only as hashes in the replicated state, so disconnecting an agent works on every replica at once.
- **Pipelines authenticate with a pipeline token**, created by an Administrator from a stack's page and shown once. Each token can only apply the stack it was created for, and can't change other stacks, routes outside a stack, users or settings. It expires after 30 days, 90 days or a year, is stored only as a hash, and is revoked from the stack's page or the Pipeline tokens page, which lists every token and flags ones that are unused or about to expire. A refused token is logged as a warning, without the token, and isn't audited: anyone who reaches the admin port can send one.

## Observability

Apiary reports what it's doing; alerting is left to the monitoring system that receives it. Apiary only shows warnings in its own UI.

### Metrics and traces

- [OpenTelemetry](https://opentelemetry.io/), the vendor-neutral standard, which Datapoint.Mediator already emits. Apiary exports over OTLP to a configured endpoint, and also offers a Prometheus `/metrics` endpoint on the admin port. Both are configurable.
- Key metrics: requests per route and status code, latency, target health, days until each certificate expires, failed renewals, each replica's Raft role and how far behind it is, and failed writes.
- Settings: `Apiary__Telemetry__OtlpEndpoint` turns on OTLP export of metrics and traces; `Apiary__Telemetry__Prometheus=false` removes `/metrics`.

### Access logs

- One JSON line per request, written to standard output, where Docker's logging drivers collect it. Exporting over OTLP is optional.
- Each line holds the time, client IP address, method, host, path, status, response size, duration, route, target and user agent.
- **Query strings are left out by default**, since they often carry tokens or personal data (e.g. `?token=…`). Headers, cookies and request bodies are never logged.
- Apiary doesn't store access logs, so their retention is set by the log pipeline that collects them.

### Personal data

- IP addresses are logged in full by default, for security investigations and rate-limit tuning. The GDPR recognizes network and information security as a legitimate interest ([Recital 49](https://gdpr-info.eu/recitals/no-49/)). An option shortens them (e.g. `203.0.113.0` instead of `203.0.113.45`): `Apiary__AccessLogs__ShortenAddresses=true` keeps the first 24 bits of IPv4 addresses and the first 48 of IPv6 ones.
- The audit log, which Apiary does store, keeps entries for a configurable period, 1 year by default. Older entries are deleted automatically.
- **Protection** keeps addresses, paths and user agents of blocked requests in memory for 24 hours and in the logs, and banned addresses in the replicated state and backups until the ban ends; it counts TLS fingerprints in memory without storing them, and looks up countries only in a file on the replica. Clients use it under Datapoint's terms and conditions, and the Protection page tells them what it keeps, so each deployment can tell its own visitors. The data protection officer's approval of this processing is assumed for the design; the sign-off and its date go here before release.
- **Signed off** by the data protection officer on 2026-11-02: full IP addresses by default, on the grounds of network and information security, and a default audit log retention of 1 year, long enough to investigate incidents found months later.

### Health checks

- **The Docker health check** passes once a replica has first caught up with the cluster, then stays healthy as long as the process responds. Swarm replaces tasks whose health check fails, so failing a replica that falls briefly behind under load would weaken the cluster when it's busiest. Falling behind shows in the metrics instead.
- **The admin port** offers `/health/live` (the process responds) and `/health/ready` (caught up, with routes and certificates loaded) for monitoring tools.
- **Targets** are checked by every replica with `GET /` every 15 seconds. Any HTTP answer, even a 404 or 500, counts as up; two failed connections or timeouts in a row count as down. A route is degraded when some of its targets are down for every replica, and down when all are. If every target of a route looks down, Apiary still sends them traffic rather than refusing it, so a wrong verdict never causes an outage on its own.
- **The public ports** have no health endpoint by default. A load balancer in front can check TCP port 443, or a path admins enable.
