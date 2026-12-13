// 此文件原先 HarmonyPrefix 覆盖 PlanetGrid.DetermineLongitudeSegmentCount，
// 改用 GalacticScale 的 LUT Rework（keyedLUTs）来代替原版 segmentTable。
//
// 该覆盖已移除，原因见 CalcSegmentsAcross.cs 顶部注释：
//   · 半径 200 时 LUT 恰好和原版表完全一致（所以原版星球没问题）；
//   · 本 mod 的卫星是真的 radius = 100，LUT 会给出和原版表不同的经度分段数；
//   · 而 PlatformSystem（地基 reformOffsets / 索引）、地形着色器的 _SegmentTable 贴图、
//     以及存档里的 reformOffsets 都只认原版 segmentTable；
//   · 两边不一致就会让地基实际建造位置与鼠标指向的地面错位（r=100 时 25 个纬度带里
//     有 14 个对不上）。
//
// 本 mod 的 planet.radius 就是真实半径，原版 segmentTable 本身随 segment 缩放，
// 不需要 GS 那套 LUT。GS 装载时由 GS 自己同时替换 PlanetGrid / PlatformSystem / UI 贴图。
//
// 如需恢复此功能，必须同时让 PlatformSystem.DetermineLongitudeSegmentCount 使用同一张表，
// 并处理旧存档中 reformOffsets 的迁移，否则会重新引入错位。
