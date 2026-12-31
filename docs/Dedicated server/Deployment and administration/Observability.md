- Logging via Serilog - sinks: console, and file in the `temp/` folder;
- additional log sinks may be added via in-process mods;
- OpenTelemetry instrumented: built-in + custom `ActivitySource`s, exported to a configurable OTel endpoint;
- opt-in support to connect the dedicated server to the operator's own Sentry (separate from the OTel endpoint above - tbd how the two overlap,
  e.g. whether Sentry is fed via its own OTel-compatible ingestion or a separate SDK integration);
- on an unhandled exception (`AppDomain.UnhandledException`), the current Serilog log file(s) from `temp/` are archived into a timestamped zip
  under the `crash/` folder, see "Configuration and deployment.md" - not a native/managed process dump, just the log trail leading up to the crash.
