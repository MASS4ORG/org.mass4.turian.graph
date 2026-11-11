# Turian Graph

Node graphs for Turian games, built on [MASS4.Graph](https://github.com/MASS4ORG/Graph): graph assets, the session's composed graph types and per-entity graph instances on the fixed tick. Domain bricks (state machines, behavior trees, shaders) add their node types; this brick owns the asset, composition and runtime host they share.

Licensed under MPL-2.0. See `package.json` for version and engine compatibility.

## Install

```sh
turian-cli brick add org.mass4.turian.graph
```

Or enable `org.mass4.turian.graph` from the Bricks panel.

## Use

- `GraphAsset` is a DataAsset holding the graph document in MASS4.Graph JSON. Its asset id is the graph's identity; copies load as their own graph. Content of node types that are not installed is preserved.
- `GraphTypes` is the session service composing one registry and one set of dataflow, control and state semantics from every `IGraphTypeModule` service. A graph brick contributes its generated module from its engine service module: `services.AddSingleton<IGraphTypeModule, TheirModule>()`. Modules that are also `IDataflowModule`, `IControlModule` or `IStateModule` bind their behaviors into the shared semantics. Conflicting identities fail when the session starts.
- `GraphRunnerComponent` runs one instance of a graph for its node, advancing it on every fixed tick with the tick as `StateTime`. Runners of the same asset share one compiled graph and instance buffer. Load and compile errors leave the runner stopped with its `Diagnostics`. Call `Raise` to send a signal, such as a state trigger.
- Node types that need host data declare required features; add them to `GraphInstances.Context` before instances start. Graphs evaluate synchronously on the game loop thread.

Editing an asset while instances run does not restart them; re-enable the runner to pick up changes.

## Source and baked packages

The regular brick contains editable code under `Runtime/`; build and test projects live under the opaque `Brick~/` roles. Keep committed `.meta` identities when editing or publishing.

`turian-cli brick pack . --precast --twin --out .bricks` compiles the code, imports the assets and writes the regular brick plus its `.bake` twin.
