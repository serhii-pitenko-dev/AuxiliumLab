# Implement 2: 0002-postgresql-docker

RV-1: does not occur with Npgsql 11.0.0. The new test passed on its first run, so `DatabaseHealthCheck` and D-2 are unchanged (step 3 of the suggested fix).

## Files
- `tests/AiSandBox.Host.UnitTests/DatabaseHealthEndpointTests.cs`: `UnresolvableHostNameIsUnhealthy` (`Host=no-such-host.invalid`): 503, body, exactly one Warning, no password in the log.

## Why it passes
- Documented: since 10.0 "NpgsqlConnection.Open now wraps SocketException with NpgsqlException when hostname can't be resolved" ([release notes 10.0](https://www.npgsql.org/doc/release-notes/10.0.html)). The [11.0.0 source](https://raw.githubusercontent.com/npgsql/npgsql/v11.0.0/src/Npgsql/Internal/NpgsqlConnector.cs) does this in `Connect` and `ConnectAsync`.
- The finding described the behavior before 10.0.

## Experiment: other failures
Scratch program (deleted) with the same connection settings and catch list as the check, Npgsql 11.0.0, fake servers on loopback.

Wrapped in `NpgsqlException`, so 503:
- unresolvable name, alone or in a host list; closed port on IPv4, IPv6, `localhost`, and the list `127.0.0.1,::1`; missing Unix socket;
- reset or close right after accept, during type loading and during `SELECT 1`;
- random text as the answer; servers that answer like HTTP, SSH, SMTP or Redis; messages in the wrong order;
- SSL required but refused, closed, reset or answered with garbage; password requested but none configured.

Not wrapped, so 500 today:

| Group | Case | Exception |
|---|---|---|
| Setting | `Host=0.0.0.0` or `Host=::` | `ArgumentException` |
| Setting | host name of about 300 characters | `ArgumentOutOfRangeException` |
| Setting | `Target Session Attributes=primary` with one host (thrown when the connection is created) | `NotSupportedException` |
| Setting | `SSL Certificate` in a folder that does not exist | `DirectoryNotFoundException` |
| Server | asks for an authentication method Npgsql does not support | `NotSupportedException` |
| Server | MySQL-like greeting, or an unknown message code | `InvalidOperationException` ("Internal Npgsql bug") |
| Server | cut-off error message | `InvalidOperationException` |
| Server | message with a length of 2 GB | `OutOfMemoryException` |

Not settled: a missing `Root Certificate` file (the fake server closed the connection before the file mattered).

## Checks
- `AiSandBox.Host.UnitTests`: 29 passed.
- Integration tests not run: no production code changed.

## Deviations from the plan
None.

## Open question for the Architect
Should any of the "not wrapped" cases give 503? I left them at 500: the assignment allowed a code change only if the new test failed, and D-2 catches nothing else. By requirement 6, the settings could count as a "malformed connection string" and the unsupported authentication method as an "authentication failure". All need an unusual setting or a server that is not a normal PostgreSQL. Covering them means catching several general exception types around the query, which would also hide our own errors that must reach the 500 handler. I recommend leaving them.
