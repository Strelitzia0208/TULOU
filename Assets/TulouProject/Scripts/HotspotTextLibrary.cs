namespace Tulou
{
    /// <summary>五个科普热点的稳定 ID；Unity 场景中只保存枚举，不重复保存文案。</summary>
    public enum HotspotId
    {
        RammedEarthWall = 0,
        WatchWindow = 1,
        RingCorridor = 2,
        Courtyard = 3,
        AncestralHall = 4
    }

    /// <summary>
    /// 科普文案集中表。文案按需求原文录入，避免在多个预制体/场景里手动复制出错。
    /// 如果需要在 Inspector 中改写，可在 Hotspot 组件上勾选 Use Custom Text 覆盖。
    /// </summary>
    public static class HotspotTextLibrary
    {
        public static string GetTitle(HotspotId id)
        {
            switch (id)
            {
                case HotspotId.RammedEarthWall: return "夯土墙";
                case HotspotId.WatchWindow: return "瞭望小窗";
                case HotspotId.RingCorridor: return "环形回廊（走马廊）";
                case HotspotId.Courtyard: return "天井";
                case HotspotId.AncestralHall: return "祖堂";
                default: return "土楼科普";
            }
        }

        public static string GetBody(HotspotId id)
        {
            switch (id)
            {
                case HotspotId.RammedEarthWall:
                    return "这是土楼标志性夯土墙，采用黄土、砂石、竹枝分层夯筑而成，墙体厚度可达1米以上。" +
                           "竹筋如同钢筋，加固墙体，兼具保温、防御、抗震的作用，是客家古建营造智慧的代表。";

                case HotspotId.WatchWindow:
                    return "土楼底层不对外开窗，只在三层以上开设狭小瞭望窗，兼具瞭望与射击功能。" +
                           "这样的设计是为了防御盗匪，敌人很难从外部攻入楼内。";

                case HotspotId.RingCorridor:
                    return "环形回廊又称走马廊，连通同一层所有房间。方便族人走动、互助，雨天不用淋雨穿行，" +
                           "是土楼内部重要的公共通道。";

                case HotspotId.Courtyard:
                    return "天井是土楼的中心庭院，承担采光、通风、雨水汇集的作用。雨水向天井汇聚，" +
                           "也寓意“四水归堂”，同时这里是族人晾晒、孩童活动的公共空间。";

                case HotspotId.AncestralHall:
                    return "祖堂位于土楼正中心，是整座土楼的精神核心，用来供奉祖先牌位，举办祭祀、婚嫁、" +
                           "宗族议事等重要仪式，体现客家人敬祖重宗的文化传统。";

                default:
                    return "暂无科普文案。";
            }
        }
    }
}
