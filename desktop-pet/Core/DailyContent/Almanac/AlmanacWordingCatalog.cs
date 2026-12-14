namespace PennyPet
{
    internal sealed class AlmanacWordingVariant
    {
        internal AlmanacWordingVariant(string id, string framingId,
            string text)
        {
            Id = id;
            FramingId = framingId;
            Text = text;
        }

        internal string Id { get; private set; }
        internal string FramingId { get; private set; }
        internal string Text { get; private set; }
    }

    internal static class AlmanacWordingCatalog
    {
        private static readonly DailyLineEntry[] Framings =
        {
            Line("F01-SOURCE-DIRECT", "我翻了下黄历，上面说今天适合{0}"),
            Line("F02-SOURCE-ITEM", "按黄历看，今天适合{0}"),
            Line("F07-SOURCE-LATE", "想{0}的话，黄历说今天正合适"),
            Line("F08-INTERESTING", "黄历上说，今天{0}挺合适")
        };

        private static readonly AlmanacWordingVariant[] Tidy =
        {
            Full("TIDY-01", "F01-SOURCE-DIRECT",
                "黄历上写着宜打扫屋子，有空就顺手收拾一下"),
            Full("TIDY-02", "F02-SOURCE-ITEM",
                "黄历里说的“扫舍”，就是打扫屋子"),
            Full("TIDY-03", "F07-SOURCE-LATE",
                "想把家里理一理的话，黄历说今天挺合适")
        };

        private static readonly AlmanacWordingVariant[] Social =
        {
            Full("SOCIAL-01", "F01-SOURCE-DIRECT",
                "黄历说今天适合见朋友，想见谁就约一下"),
            Full("SOCIAL-02", "F02-SOURCE-ITEM",
                "今天的黄历写着宜会友，正好约朋友坐一会儿"),
            Full("SOCIAL-03", "F07-SOURCE-LATE",
                "想找朋友聊聊天的话，黄历说今天挺合适")
        };

        private static readonly AlmanacWordingVariant[] Learning =
        {
            Full("LEARNING-01", "F01-SOURCE-DIRECT",
                "黄历说今天适合学点新东西，想学什么就从简单的开始"),
            Full("LEARNING-02", "F02-SOURCE-ITEM",
                "黄历上说今天宜学习，有没看完的教程可以接着看"),
            Full("LEARNING-03", "F07-SOURCE-LATE",
                "想练练手艺的话，黄历说今天正合适")
        };

        private static readonly AlmanacWordingVariant[] Plants =
        {
            Full("PLANTS-01", "F01-SOURCE-DIRECT",
                "黄历上写着宜栽种，想种点花草可以趁今天动手"),
            Full("PLANTS-02", "F02-SOURCE-ITEM",
                "我看黄历上写着宜栽种，有花苗的话可以栽两株"),
            Full("PLANTS-03", "F07-SOURCE-LATE",
                "打算种点花草的话，黄历说今天挺合适")
        };

        private static readonly AlmanacWordingVariant[] Haircut =
        {
            Full("HAIRCUT-01", "F01-SOURCE-DIRECT",
                "想剪头发的话，黄历说今天挺合适"),
            Full("HAIRCUT-02", "F02-SOURCE-ITEM",
                "今天的黄历写着宜理发，想剪就约个时间"),
            Full("HAIRCUT-03", "F07-SOURCE-LATE",
                "我看黄历上写着宜理发，想修修发尾也可以")
        };

        private static readonly AlmanacWordingVariant[] NailCare =
        {
            Full("NAILCARE-01", "F01-SOURCE-DIRECT",
                "黄历说今天宜剪指甲，闲下来可以修一修"),
            Full("NAILCARE-02", "F02-SOURCE-ITEM",
                "黄历里说的“整手足甲”，就是修剪手脚的指甲"),
            Full("NAILCARE-03", "F07-SOURCE-LATE",
                "想修一修指甲的话，黄历说今天正合适")
        };

        private static readonly AlmanacWordingVariant[] Bath =
        {
            Full("BATH-01", "F01-SOURCE-DIRECT",
                "黄历上写着宜沐浴，忙完洗个热水澡也挺舒服"),
            Full("BATH-02", "F02-SOURCE-ITEM",
                "黄历里说的“沐浴”，就是平常说的洗澡"),
            Full("BATH-03", "F07-SOURCE-LATE",
                "想洗个澡放松一下的话，黄历说今天挺合适")
        };

        private static readonly AlmanacWordingVariant[] OutingYi =
        {
            Full("OUTING-YI-01", "F01-SOURCE-DIRECT",
                "黄历说今天宜出行，打算出门可以先看看天气"),
            Full("OUTING-YI-02", "F02-SOURCE-ITEM",
                "黄历上写着宜出行，准备出远门的话，可以先看看路况"),
            Full("OUTING-YI-03", "F07-SOURCE-LATE",
                "我翻了下黄历，上面说今天适合出门走走"),
            Full("OUTING-YI-04", "F08-INTERESTING",
                "想出门透透气的话，按黄历的说法，今天挺合适"),
            Full("OUTING-YI-05", "F01-SOURCE-DIRECT",
                "今天的黄历写着宜出行，有想去的地方就挑个时间")
        };

        private static readonly AlmanacWordingVariant[] OutingJi =
        {
            Full("OUTING-JI-01", "F01-SOURCE-DIRECT",
                "黄历上写着“忌出行”，有事出门就看看天气和路况"),
            Full("OUTING-JI-02", "F02-SOURCE-ITEM",
                "今天的黄历写着忌出行，该出门就出门，记得看天气"),
            Full("OUTING-JI-03", "F07-SOURCE-LATE",
                "黄历说今天忌出行，有安排就照旧，出门前看看天气")
        };

        private static readonly AlmanacWordingVariant[] Clothing =
        {
            Full("CLOTHING-01", "F01-SOURCE-DIRECT",
                "黄历上写着宜裁衣，有件衣服想改的话，可以找个空当"),
            Full("CLOTHING-02", "F02-SOURCE-ITEM",
                "黄历里说的“裁衣”，就是裁剪布料做衣服"),
            Full("CLOTHING-03", "F07-SOURCE-LATE",
                "想动手做件衣服的话，黄历说今天挺合适")
        };

        private static readonly AlmanacWordingVariant[] Relationship =
        {
            Full("RELATIONSHIP-01", "F01-SOURCE-DIRECT",
                "黄历上写着宜嫁娶，有亲友办喜事的话，记得道声恭喜"),
            Full("RELATIONSHIP-02", "F02-SOURCE-ITEM",
                "黄历说今天宜办喜事，婚事有了安排就照原计划来"),
            Full("RELATIONSHIP-03", "F07-SOURCE-LATE",
                "我翻了下黄历，上面写着宜嫁娶，听着就挺喜庆")
        };

        private static readonly AlmanacWordingVariant[] Moving =
        {
            Full("MOVING-01", "F01-SOURCE-DIRECT",
                "黄历上写着宜搬家，已经定了日子就按原计划来"),
            Full("MOVING-02", "F02-SOURCE-ITEM",
                "黄历说今天宜搬家，正要搬的话，可以先收拾随身物品"),
            Full("MOVING-03", "F07-SOURCE-LATE",
                "我翻了下黄历，上面说今天适合搬进新家")
        };

        private static readonly AlmanacWordingVariant[] Conservative =
        {
            Full("CONSERVATIVE-01", "F01-SOURCE-DIRECT",
                "按黄历的说法，今天少折腾一点，手头的事照常做就好"),
            Full("CONSERVATIVE-02", "F02-SOURCE-ITEM",
                "黄历上说今天宜安稳些，已经安排好的事照常办就行"),
            Full("CONSERVATIVE-03", "F07-SOURCE-LATE",
                "我看黄历上的意思是少折腾，今天照常过就好")
        };

        internal static AlmanacWordingVariant[] GetFullVariants(
            AlmanacTopic topic, bool isYi)
        {
            switch (topic)
            {
                case AlmanacTopic.Tidy: return Tidy;
                case AlmanacTopic.Social: return Social;
                case AlmanacTopic.Learning: return Learning;
                case AlmanacTopic.Plants: return Plants;
                case AlmanacTopic.Haircut: return Haircut;
                case AlmanacTopic.NailCare: return NailCare;
                case AlmanacTopic.Bath: return Bath;
                case AlmanacTopic.Outing: return isYi ? OutingYi : OutingJi;
                case AlmanacTopic.ClothingCraft: return Clothing;
                case AlmanacTopic.RelationshipCelebration:
                    return Relationship;
                case AlmanacTopic.MovingHome: return Moving;
                case AlmanacTopic.ConservativeDay: return Conservative;
                default: return new AlmanacWordingVariant[0];
            }
        }

        internal static DailyLineEntry[] GetFramings(AlmanacTopic topic,
            bool isYi)
        {
            if (!AlmanacSemanticCatalog.CanUseLightEnding(topic, isYi))
                return new DailyLineEntry[0];
            return Framings;
        }

        internal static DailyLineEntry[] GetCores(AlmanacTopic topic,
            bool isYi)
        {
            if (!isYi) return new DailyLineEntry[0];
            switch (topic)
            {
                case AlmanacTopic.Tidy:
                    return Lines("TIDY-C01", "收拾屋子",
                        "TIDY-C02", "打扫屋子");
                case AlmanacTopic.Social:
                    return Lines("SOCIAL-C01", "和朋友见面",
                        "SOCIAL-C02", "找朋友聊天");
                case AlmanacTopic.Learning:
                    return Lines("LEARNING-C01", "学点东西",
                        "LEARNING-C02", "练手艺");
                case AlmanacTopic.Plants:
                    return Lines("PLANTS-C01", "种花种草",
                        "PLANTS-C02", "照顾花草");
                case AlmanacTopic.Haircut:
                    return Lines("HAIRCUT-C01", "剪头发",
                        "HAIRCUT-C02", "理发");
                case AlmanacTopic.NailCare:
                    return Lines("NAILCARE-C01", "修指甲",
                        "NAILCARE-C02", "剪指甲");
                case AlmanacTopic.Bath:
                    return Lines("BATH-C01", "洗澡",
                        "BATH-C02", "泡澡");
                case AlmanacTopic.ClothingCraft:
                    return Lines("CLOTHING-C01", "做衣服",
                        "CLOTHING-C02", "改衣服");
                default:
                    return new DailyLineEntry[0];
            }
        }

        private static AlmanacWordingVariant Full(string id,
            string framingId, string text)
        {
            return new AlmanacWordingVariant(id, framingId, text);
        }

        private static DailyLineEntry Line(string id, string text)
        {
            return new DailyLineEntry(id, text);
        }

        private static DailyLineEntry[] Lines(string firstId,
            string firstText, string secondId, string secondText)
        {
            return new[]
            {
                Line(firstId, firstText),
                Line(secondId, secondText)
            };
        }
    }
}
