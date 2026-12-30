# Changelog

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this brick adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

- Change: take sizes from the theme

## [1.5.0]

- Added: behavior trees run in graphs
- Added: bool, int, float, vector and object variables, and the Compare, Logic, Math and When nodes
- Added: node behaviors read the node they run.
- Added: Graph Properties panel
- Added: `IGraphSaveHook.BeforeSave`.
- Changed: the dependencies of graphs that a graph depends on are registered too.
- Fixed: a node behavior can stop its own runner or evaluate another one during a tick.

## [1.4.0]

- Fixed: graph assets load in NativeAOT games.

## [1.3.0]

- Added: `GraphSaveHooks`, so a brick's editor code can run work after a graph save.
- Added: `GraphTypeModules` and `GraphViewDecorators`, so a brick's editor code can add node types and decorate the graph view.
- Added: `IGraphLowering` and `GraphTypes.Lower`, which rewrite a document before it compiles; `Instances` compiles the lowered form.
- Added: graph assets, composed graph types and per-entity graph runners.
- Added: graph editor for `.dataasset` graph assets (Guinevere graph canvas, palette, undo and redo through the studio history).
