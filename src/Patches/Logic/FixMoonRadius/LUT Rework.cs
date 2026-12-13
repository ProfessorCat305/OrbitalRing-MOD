// 原 GalacticScale LUT Rework（keyedLUTs / classicLUT）实现，随
// PlanetGrid.DetermineLongitudeSegmentCount 的覆盖一起移除，原因见 CalcSegmentsAcross.cs
// 顶部注释。原实现保留在 git 历史中（提交 8dd4bdb「v0.9.22和v0.9.23」）。
//
// 结论：只有 planet.radius 与真实半径脱钩（GS 的 radius 固定 200 + scale 缩放）时才需要
// LUT；本 mod 的小卫星直接使用 radius = 100，原版 segmentTable 即可保证 PlanetGrid、
// PlatformSystem 与地形着色器三者一致。
