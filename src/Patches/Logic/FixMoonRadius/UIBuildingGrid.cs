// 原 UIBuildingGrid.Update 前缀：负责把 GalacticScale 的 LUT 写进网格着色器的
// _SegmentTable 贴图（refreshGridRadius / LUT512）。它原本就从未被触发
// （refreshGridRadius 没有任何地方赋值），随 PlanetGrid LUT 覆盖一起移除。
//
// 现在建筑/地基网格直接使用原版 segmentTable，游戏自带的 _SegmentTable 贴图就是按这张表
// 烘培的，不需要再改贴图。原因详见 CalcSegmentsAcross.cs 顶部注释。
