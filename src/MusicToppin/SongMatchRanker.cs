using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace MusicToppin;

/// <summary>
/// 搜索候选「歌名 + 歌手」本地加权重排与防错歌守卫（纯函数、零外部依赖、可离线单测）。
/// 解决平台搜索盲取第 1 条或原唱无版权时顺延播到翻唱/DJ/不同歌手同名曲的问题。
/// </summary>
internal static class SongMatchRanker
{
    internal sealed class ScoredItem<T>
    {
        public T Item;
        public int OriginalIndex;
        public double Score;
        public bool MatchedArtist;
        public bool WholeTitleExact;
        public bool HasUnmatchedToken;
    }

    internal sealed class ParsedQuery
    {
        public string Raw = "";
        public string Norm = "";
        public string Compact = "";
        public string[] Tokens = new string[0];
        public bool HasExplicitSplit;
        public string ExplicitLeft = "";
        public string ExplicitRight = "";
        public bool WantsCover;
        public bool WantsDj;
        public bool WantsInstrumental;
        public bool WantsLive;
    }

    private static readonly Regex FeatSplitPattern = new Regex(
        @"\s+(?:feat\.?|ft\.?|with)\s+",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex ExplicitSepPattern = new Regex(
        @"\s+(?:-|–|—|/|\\|by)\s+|\s*[—–]\s*",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static readonly Regex CjkDashSplitPattern = new Regex(
        @"^([^\-]+?)-([^\-]+)$",
        RegexOptions.Compiled);

    private static readonly string[] CoverMarkers =
    {
        "翻唱", "cover", "翻弹", "翻奏", "吉他弹唱", "吉他版", "钢琴版", "八音盒", "口琴", "铃声", "片段", "试听", "女声版", "男声版", "女生版", "男生版", "烟嗓", "戏腔", "童声"
    };

    private static readonly string[] DjMarkers =
    {
        "dj版", "dj", "remix", "蹦迪", "电音版", "抖音", "热播版", "加速", "慢放", "升调", "降调", "nightcore", "sped up", "slowed", "0.8x", "0.9x", "1.2x", "1.25x"
    };

    private static readonly string[] InstrumentalMarkers =
    {
        "伴奏", "纯音乐", "无人声", "消音", "instrumental", "karaoke", "ktv", "off vocal", "inst."
    };

    private static readonly string[] LiveMarkers =
    {
        "live", "现场", "演唱会", "合唱版"
    };

    // 常用汉字繁体->简体折叠表（由系统 NLS LCMAP_SIMPLIFIED_CHINESE 离线生成烘焙的纯静态表，零外部依赖）
    private const string TradChars =
        "\u4e1f\u4e26\u4e82\u4e99\u4e9e\u4f0b\u4f15\u4f47\u4f48\u4f54\u4f6a\u4f75\u4f86\u4f96\u4fb6\u4fb7\u4fc1\u4fc2\u4fe0\u5000\u5006\u5009\u500b\u5011\u5016\u5023\u502b\u5049\u5074\u5075\u507a\u507d\u5091\u5096\u5098\u5099\u50a2\u50ad\u50af\u50b3\u50b4\u50b5\u50b7\u50be\u50c2\u50c5\u50c7\u50c9\u50d1\u50d5\u50e5\u50e8\u50f1\u50f9\u5100\u5102\u5104\u5105\u5108\u5109\u5110\u5114\u5115\u5118\u511f\u512a\u5132\u5137\u5138\u513a\u513b\u513c\u5147\u514c\u5152\u5157\u5167\u5169\u518a\u5191\u51aa\u51c8\u51cd\u51dc\u51f1\u5225\u522a\u5244\u5247\u524b\u524e\u525b\u525d\u526e\u5274\u5275\u5277\u5283\u5287\u5289\u528a\u528c\u528d\u5291\u52bb\u52c1\u52d5\u52d7\u52d9\u52db\u52dd\u52de\u52e2\u52e3\u52e6\u52f1\u52f5\u52f8\u52fb\u532d\u532f\u5331\u5340\u5354\u5379\u537b\u5399\u53ad\u53b2\u53b4\u53c3\u53e2\u540b\u5433\u5436\u5442\u544e\u54bc\u54e1\u5504\u5538\u554f\u555e\u555f\u5563\u559a\u55aa\u55ab\u55ac\u55ae\u55b2\u55c6\u55c7\u55ce\u55da\u55e9\u55f6\u5606\u560d\u5614\u5616\u5617\u561c\u5629\u562e\u562f\u5630\u5635\u5638\u5641\u5653\u5660\u5665\u5666\u566f\u5672\u5674\u5678\u5679\u5680\u5687\u568c\u5695\u5699\u56a5\u56a6\u56a8\u56ae\u56b3\u56b4\u56b6\u56c0\u56c1\u56c2\u56c5\u56c8\u56c9\u56cc\u56d1\u56ea\u5707\u570b\u570d\u5712\u5713\u5716\u5718\u5770\u57e1\u57f7\u5805\u580a\u581d\u582f\u5831\u5834\u583f\u584a\u584b\u584f\u5852\u5857\u5862\u5864\u5875\u5879\u588a\u5891\u589c\u58ae\u58b3\u58bb\u58be\u58c7\u58ce\u58d3\u58d8\u58d9\u58da\u58de\u58df\u58e2\u58e9\u58ef\u58fa\u58fd\u5920\u5922\u593e\u5950"
        + "\u5967\u5969\u596a\u596e\u599d\u59b3\u59cd\u59e6\u59ea\u5a1b\u5a41\u5a66\u5a6d\u5aa7\u5aaf\u5abc\u5abd\u5ad7\u5af5\u5afb\u5b08\u5b0b\u5b0c\u5b19\u5b1d\u5b21\u5b24\u5b2a\u5b30\u5b38\u5b43\u5b4c\u5b6b\u5b78\u5b7f\u5bae\u5be2\u5be6\u5be7\u5be9\u5beb\u5bec\u5bf5\u5bf6\u5c07\u5c08\u5c0b\u5c0d\u5c0e\u5c37\u5c46\u5c5c\u5c5d\u5c62\u5c64\u5c68\u5c6c\u5ca1\u5ca7\u5cf4\u5cf6\u5cfd\u5d0d\u5d17\u5d19\u5d20\u5d22\u5d33\u5d50\u5d52\u5d81\u5d84\u5d87\u5d97\u5da0\u5da7\u5db8\u5dba\u5dbc\u5dbd\u5dcb\u5dd1\u5dd2\u5dd4\u5dd6\u5df0\u5df9\u5e25\u5e2b\u5e33\u5e36\u5e40\u5e43\u5e57\u5e58\u5e5f\u5e63\u5e6b\u5e6c\u5e79\u5e7e\u5e82\u5eab\u5ec1\u5ec2\u5ec4\u5ec8\u5eda\u5edd\u5edf\u5ee0\u5ee1\u5ee2\u5ee3\u5ee9\u5eec\u5ef1\u5ef3\u5f12\u5f14\u5f33\u5f35\u5f37\u5f46\u5f48\u5f4a\u5f4c\u5f4e\u5f59\u5f65\u5f6b\u5f7f\u5f91\u5f9e\u5fa0\u5fa9\u5fac\u5fb9\u6046\u6065\u6085\u60b5\u60b6\u60bd\u60e1\u60f1\u60f2\u60fb\u611b\u611c\u6128\u6134\u6137\u613e\u6144\u6147\u614b\u614d\u6158\u615a\u615f\u6163\u616a\u616b\u616e\u6173\u6176\u617c\u6182\u618a\u6190\u6191\u6192\u619a\u61a4\u61ab\u61ae\u61b2\u61b6\u61c7\u61c9\u61cc\u61cd\u61de\u61df\u61e3\u61e8\u61f2\u61f6\u61f7\u61f8\u61fa\u61fc\u61fe\u6200\u6207\u6209\u6214\u6227\u6229\u6230\u6232\u6236\u6250\u6260\u6262\u627a\u6283\u6286\u628e\u62b4\u62cb\u6336\u633e\u634d\u6368\u636b\u6372\u6383\u6384\u6399\u639b\u63a1\u63c0\u63da\u63db\u63ee\u63f9\u6406\u640d\u6416\u6417\u641f\u6436\u6451\u645c\u645f\u646f\u6473\u6476\u647b\u6488\u6490\u6493\u649a\u649f\u64a2\u64a3\u64a5\u64ab"
        + "\u64b2\u64b3\u64bb\u64be\u64bf\u64c1\u64c4\u64c7\u64ca\u64cb\u64d4\u64da\u64e0\u64e3\u64ec\u64ef\u64f0\u64f1\u64f2\u64f4\u64f7\u64fa\u64fb\u64fc\u64fe\u6504\u6506\u650f\u6514\u6516\u6519\u651b\u651c\u651d\u6522\u6523\u6524\u652a\u652c\u6537\u6557\u6558\u6575\u6578\u6582\u6583\u6595\u65ac\u65b7\u65c2\u6642\u6649\u665d\u665e\u6688\u6689\u6698\u66a2\u66ab\u66b1\u66b8\u66c4\u66c6\u66c7\u66c9\u66d6\u66e0\u66ec\u66f8\u6703\u6727\u672e\u6747\u6771\u6799\u67b4\u67f5\u687f\u6894\u689d\u689f\u68c4\u68d6\u68d7\u68df\u68e7\u68f2\u690f\u694a\u6953\u6968\u696d\u6975\u69a6\u69aa\u69ae\u69bf\u69c3\u69cb\u69cd\u69d3\u69e7\u69e8\u69f3\u6a01\u6a02\u6a05\u6a11\u6a13\u6a19\u6a1e\u6a23\u6a38\u6a39\u6a3a\u6a48\u6a4b\u6a5f\u6a62\u6a6b\u6a81\u6a89\u6a94\u6a9c\u6aa2\u6aa3\u6aaf\u6ab3\u6ab8\u6abb\u6ac3\u6ad3\u6ada\u6adb\u6add\u6ade\u6adf\u6ae5\u6ae7\u6ae8\u6aea\u6aec\u6af3\u6af8\u6afa\u6afb\u6b04\u6b0a\u6b0f\u6b12\u6b16\u6b1e\u6b3d\u6b4e\u6b50\u6b5f\u6b61\u6b72\u6b77\u6b78\u6b7f\u6b98\u6b9e\u6ba4\u6bab\u6bae\u6baf\u6bb2\u6bba\u6bbc\u6bc0\u6bc6\u6bcc\u6bec\u6bff\u6c08\u6c0c\u6c23\u6c2b\u6c2c\u6c33\u6c3e\u6c4d\u6c4e\u6c59\u6c7a\u6c92\u6c96\u6cc1\u6d29\u6d36\u6d6c\u6d79\u6d87\u6dbc\u6dd2\u6dda\u6de5\u6de8\u6dea\u6df5\u6df6\u6dfa\u6e19\u6e1b\u6e26\u6e2c\u6e3e\u6e4a\u6e5e\u6e67\u6e6f\u6e88\u6e96\u6e9d\u6eab\u6ebc\u6ec4\u6ec5\u6ecc\u6ece\u6eec\u6eef\u6ef2\u6ef7\u6ef8\u6efe\u6eff\u6f01\u6f1a\u6f22\u6f23\u6f2c\u6f32\u6f38\u6f3f\u6f41\u6f51\u6f54\u6f5b\u6f5f\u6f64\u6f6f\u6f70\u6f77\u6f7f\u6f80\u6f86\u6f87\u6f97"
        + "\u6fa0\u6fa4\u6fa9\u6fae\u6fb1\u6fc1\u6fc3\u6fd5\u6fd8\u6fdb\u6fdf\u6fe4\u6feb\u6ff0\u6ff1\u6ffa\u6ffc\u6ffe\u7005\u7006\u7009\u700b\u700f\u7015\u7018\u701d\u701f\u7020\u7027\u7028\u7030\u7032\u703e\u7043\u7044\u7051\u7055\u7058\u705d\u7063\u7064\u707d\u70ba\u70cf\u70f4\u7121\u7149\u7152\u7159\u7162\u7165\u7169\u716c\u7192\u7197\u71b1\u71be\u71c1\u71c4\u71c8\u71c9\u71d0\u71d2\u71d9\u71dc\u71df\u71e6\u71ec\u71ed\u71f4\u71fc\u71fe\u720d\u7210\u721b\u722d\u723a\u723e\u7246\u7258\u726a\u7274\u727d\u7296\u729b\u72a2\u72a7\u72c0\u72f9\u72fd\u7319\u7336\u733b\u7344\u7345\u734e\u7368\u736a\u736b\u736e\u7370\u7372\u7375\u7377\u7378\u737a\u737b\u737c\u7380\u7386\u73a8\u73ee\u73fe\u743a\u743f\u744b\u7463\u7464\u7469\u746a\u746f\u7489\u74a3\u74a6\u74b0\u74bd\u74ca\u74cf\u74d4\u74d6\u74da\u750c\u7515\u7522\u7526\u755d\u7562\u756b\u756c\u7570\u7576\u7587\u758a\u75bf\u75d9\u75e0\u75f2\u75f3\u75fa\u760b\u760d\u7613\u761e\u7621\u7627\u763a\u7642\u7646\u7647\u7649\u7658\u765f\u7661\u7662\u7664\u7665\u7669\u766c\u766d\u766e\u7670\u7671\u7672\u767c\u769a\u76b0\u76b8\u76ba\u76bb\u76dc\u76de\u76e1\u76e3\u76e4\u76e7\u76ea\u7725\u773e\u774f\u775c\u775e\u776a\u7787\u779e\u77ad\u77bc\u77c7\u77d3\u77da\u77ef\u7832\u7843\u7864\u7868\u786f\u78a9\u78ad\u78ba\u78bc\u78da\u78e3\u78e7\u78ef\u78fd\u790e\u7919\u7926\u792a\u792b\u792c\u7931\u7945\u7947\u7950\u7955\u797f\u798d\u798e\u79a6\u79aa\u79ae\u79b0\u79b1\u79bf\u79c8\u7a05\u7a08\u7a1c\u7a1f\u7a2e\u7a31\u7a40\u7a4c\u7a4d\u7a4e\u7a61\u7a62\u7a69\u7a6b\u7aa9"
        + "\u7aaa\u7aae\u7aaf\u7ab6\u7aba\u7ac4\u7ac5\u7ac7\u7aca\u7af6\u7b3b\u7b46\u7b4d\u7b67\u7b84\u7b87\u7b8b\u7b8f\u7bc0\u7bc4\u7bc9\u7bcb\u7be0\u7be4\u7be9\u7bf3\u7c00\u7c0d\u7c11\u7c1e\u7c21\u7c23\u7c2b\u7c37\u7c3d\u7c3e\u7c43\u7c4c\u7c50\u7c5c\u7c5f\u7c60\u7c64\u7c65\u7c69\u7c6a\u7c6c\u7c6e\u7c72\u7cb5\u7cdd\u7cde\u7ce2\u7ce7\u7cf0\u7cf2\u7cf4\u7cf6\u7cfe\u7d00\u7d02\u7d04\u7d05\u7d06\u7d07\u7d08\u7d09\u7d0b\u7d0d\u7d10\u7d13\u7d14\u7d15\u7d17\u7d19\u7d1a\u7d1b\u7d1c\u7d21\u7d30\u7d31\u7d32\u7d33\u7d39\u7d3a\u7d3c\u7d3f\u7d40\u7d42\u7d43\u7d44\u7d46\u7d4e\u7d50\u7d55\u7d5b\u7d5e\u7d61\u7d62\u7d66\u7d68\u7d71\u7d72\u7d73\u7d79\u7d81\u7d83\u7d86\u7d88\u7d8f\u7d93\u7d9c\u7d9e\u7da0\u7da2\u7da3\u7dac\u7dad\u7db0\u7db1\u7db2\u7db4\u7db5\u7db8\u7db9\u7dba\u7dbb\u7dbd\u7dbe\u7dbf\u7dc4\u7dc7\u7dca\u7dcb\u7dd2\u7dd7\u7dd8\u7dd9\u7dda\u7ddd\u7dde\u7de0\u7de1\u7de3\u7de6\u7de8\u7de9\u7dec\u7def\u7df1\u7df2\u7df4\u7df6\u7df9\u7dfb\u7e08\u7e09\u7e0a\u7e0b\u7e10\u7e11\u7e1a\u7e1b\u7e1d\u7e1e\u7e1f\u7e23\u7e2b\u7e2d\u7e2e\u7e2f\u7e31\u7e32\u7e33\u7e34\u7e35\u7e36\u7e37\u7e39\u7e3d\u7e3e\u7e43\u7e45\u7e46\u7e48\u7e52\u7e54\u7e55\u7e5a\u7e5e\u7e61\u7e62\u7e69\u7e6a\u7e6b\u7e6d\u7e6f\u7e70\u7e73\u7e79\u7e7c\u7e7d\u7e7e\u7e88\u7e8a\u7e8c\u7e8d\u7e8f\u7e93\u7e94\u7e96\u7e98\u7e9c\u7f3d\u7f48\u7f4c\u7f70\u7f75\u7f77\u7f85\u7f86\u7f88\u7f8b\u7fa5\u7fa8\u7fa9\u7fd2\u7ff9\u8011\u802c\u8056\u805e\u806f\u8070\u8072\u8073\u8075\u8076\u8077\u8079\u807d\u807e\u8085\u8105\u8108\u811b\u8123\u8127\u8129\u812b"
        + "\u8139\u814e\u8161\u8166\u816b\u8173\u8178\u8183\u819a\u81a0\u81a9\u81bd\u81be\u81bf\u81c9\u81cd\u81cf\u81d8\u81da\u81df\u81e0\u81e5\u81e8\u81fa\u8207\u8208\u8209\u820a\u8259\u8263\u8264\u8266\u826b\u8271\u8277\u8278\u8290\u82bb\u82e7\u830d\u8332\u834a\u838a\u8396\u83a2\u83a7\u83ef\u83f4\u8407\u840a\u842c\u8435\u8449\u8452\u8457\u8466\u846f\u8477\u8494\u849e\u84bc\u84c0\u84cb\u84ee\u84ef\u84fd\u8506\u8514\u851e\u8523\u8525\u8526\u852d\u8541\u8546\u854e\u8553\u8555\u8558\u8562\u8569\u856a\u856d\u8577\u8588\u858a\u858c\u8591\u8594\u859f\u85a6\u85a7\u85a9\u85ba\u85cd\u85ce\u85dd\u85e5\u85ea\u85f6\u85f7\u85f9\u85fa\u8604\u8606\u8607\u860a\u860b\u8617\u861a\u861e\u8622\u862d\u863a\u863f\u8655\u865b\u865c\u865f\u8667\u86fa\u86fb\u8706\u8755\u8766\u8778\u8784\u879e\u87a2\u87bb\u87c4\u87c8\u87e3\u87ec\u87ef\u87f2\u87f6\u87fb\u8805\u8806\u8810\u8811\u8814\u881f\u8823\u8831\u8836\u883b\u884a\u8853\u885b\u885d\u8879\u889e\u88ca\u88cf\u88dc\u88dd\u88e1\u88fd\u8907\u8932\u8933\u8938\u893b\u8956\u895d\u8960\u8964\u896a\u896c\u896f\u8972\u8988\u898b\u898f\u8993\u8996\u8998\u89a1\u89a6\u89aa\u89ac\u89af\u89b2\u89b7\u89ba\u89bd\u89bf\u89c0\u89d4\u89f4\u89f6\u89f8\u8a02\u8a03\u8a08\u8a0a\u8a0c\u8a0e\u8a10\u8a13\u8a15\u8a16\u8a17\u8a18\u8a1b\u8a1d\u8a1f\u8a22\u8a23\u8a25\u8a2a\u8a2d\u8a31\u8a34\u8a36\u8a3a\u8a3b\u8a3c\u8a41\u8a46\u8a4e\u8a50\u8a52\u8a54\u8a55\u8a58\u8a5b\u8a5e\u8a60\u8a61\u8a62\u8a63\u8a66\u8a69\u8a6b\u8a6c\u8a6d\u8a6e\u8a70\u8a71\u8a72\u8a73\u8a75\u8a7c\u8a7f\u8a84\u8a85\u8a86"
        + "\u8a87\u8a8c\u8a8d\u8a91\u8a92\u8a95\u8a98\u8a9a\u8a9e\u8aa0\u8aa1\u8aa3\u8aa4\u8aa5\u8aa6\u8aa8\u8aaa\u8ab0\u8ab2\u8ab6\u8ab9\u8abc\u8abf\u8ac2\u8ac4\u8ac7\u8ac9\u8acb\u8acd\u8acf\u8ad1\u8ad2\u8ad6\u8ad7\u8adb\u8adc\u8ade\u8ae2\u8ae4\u8ae6\u8ae7\u8aeb\u8aed\u8aee\u8af1\u8af3\u8af6\u8af7\u8af8\u8afa\u8afc\u8afe\u8b00\u8b01\u8b02\u8b04\u8b05\u8b0a\u8b0e\u8b10\u8b14\u8b16\u8b17\u8b19\u8b1a\u8b1b\u8b1d\u8b20\u8b28\u8b2b\u8b2c\u8b33\u8b39\u8b3e\u8b49\u8b4e\u8b4f\u8b56\u8b58\u8b59\u8b5a\u8b5c\u8b5f\u8b6b\u8b6f\u8b70\u8b74\u8b77\u8b7d\u8b80\u8b8a\u8b8e\u8b92\u8b93\u8b95\u8b96\u8b9a\u8b9c\u8b9e\u8c48\u8c4e\u8c50\u8c54\u8c6c\u8c8d\u8c93\u8c9d\u8c9e\u8ca0\u8ca1\u8ca2\u8ca7\u8ca8\u8ca9\u8caa\u8cab\u8cac\u8caf\u8cb0\u8cb2\u8cb3\u8cb4\u8cb6\u8cb7\u8cb8\u8cba\u8cbb\u8cbc\u8cbd\u8cbf\u8cc0\u8cc1\u8cc2\u8cc3\u8cc4\u8cc5\u8cc7\u8cc8\u8cca\u8cd1\u8cd2\u8cd3\u8cd5\u8cda\u8cdc\u8cde\u8ce0\u8ce1\u8ce2\u8ce3\u8ce4\u8ce6\u8ce7\u8cea\u8cec\u8ced\u8cf4\u8cfa\u8cfb\u8cfc\u8cfd\u8cfe\u8d04\u8d05\u8d08\u8d0a\u8d0d\u8d0f\u8d10\u8d13\u8d16\u8d17\u8d1b\u8d95\u8d99\u8da8\u8db2\u8de1\u8dfc\u8e10\u8e21\u8e2b\u8e34\u8e4c\u8e55\u8e60\u8e63\u8e64\u8e7a\u8e89\u8e8a\u8e8b\u8e8d\u8e91\u8e92\u8e93\u8e95\u8e9a\u8ea1\u8ea5\u8ea6\u8eaa\u8ec0\u8eca\u8ecb\u8ecc\u8ecd\u8ed2\u8ed4\u8edb\u8edf\u8eeb\u8ef8\u8ef9\u8efa\u8efb\u8efc\u8efe\u8f03\u8f05\u8f07\u8f09\u8f0a\u8f12\u8f13\u8f14\u8f15\u8f1b\u8f1c\u8f1d\u8f1e\u8f1f\u8f25\u8f26\u8f29\u8f2a\u8f2f\u8f33\u8f38\u8f3b\u8f3e\u8f3f\u8f42\u8f44\u8f45\u8f46\u8f49\u8f4d\u8f4e\u8f54"
        + "\u8f5f\u8f61\u8f62\u8f64\u8fa6\u8fad\u8fae\u8faf\u8fb2\u8fc6\u8ff4\u8ffa\u9015\u9019\u9023\u9031\u9032\u904a\u904b\u904e\u9054\u9055\u9059\u905c\u905e\u9060\u9069\u9072\u9077\u9078\u907a\u907c\u9081\u9084\u9087\u908a\u908f\u9090\u90c3\u90df\u90f5\u9106\u9109\u9112\u9114\u9116\u9127\u912d\u9130\u9132\u9134\u9136\u913a\u9148\u9183\u919c\u919e\u91ab\u91ac\u91c0\u91c1\u91c3\u91c5\u91cb\u91d0\u91d3\u91d4\u91d5\u91d7\u91d8\u91d9\u91dd\u91e3\u91e4\u91e6\u91e7\u91e9\u91ec\u91f5\u91f7\u91f9\u9200\u9201\u9204\u9209\u920d\u9210\u9211\u9214\u9215\u921e\u9223\u9225\u9226\u9227\u922e\u9230\u9233\u9234\u9237\u9238\u9239\u923a\u923d\u923e\u923f\u9240\u9245\u9246\u9248\u9249\u924b\u924d\u9251\u9257\u925a\u925b\u925e\u9264\u9266\u926c\u926d\u9278\u927a\u927b\u927f\u9280\u9283\u9285\u9291\u9293\u9296\u9298\u929a\u929c\u92a0\u92a3\u92a5\u92a6\u92a8\u92a9\u92aa\u92ab\u92ac\u92b2\u92b3\u92b7\u92b9\u92bb\u92bc\u92c1\u92c3\u92c5\u92c7\u92cc\u92cf\u92d2\u92dd\u92df\u92e4\u92e6\u92e8\u92ea\u92ee\u92ef\u92f0\u92f1\u92f8\u92fc\u9301\u9304\u9306\u9308\u9310\u9312\u9315\u9318\u9319\u931a\u931b\u931f\u9320\u9322\u9326\u9328\u932b\u932e\u932f\u9333\u9336\u9338\u9346\u9347\u934a\u934b\u934d\u9354\u9358\u935b\u9364\u9365\u936c\u9370\u9375\u9376\u937a\u937e\u9382\u938a\u9394\u9396\u9397\u9398\u93a2\u93a3\u93a6\u93a7\u93a9\u93aa\u93ac\u93ae\u93b0\u93b3\u93b5\u93c3\u93c7\u93c8\u93cc\u93cd\u93d1\u93d7\u93d8\u93dc\u93dd\u93de\u93df\u93e1\u93e2\u93e4\u93e8\u93f5\u93f7\u93f9\u93fd\u9403\u9409\u940b\u9410\u9412\u9413"
        + "\u9414\u9418\u9419\u9420\u9428\u942b\u942e\u9432\u9433\u9435\u9438\u943a\u943d\u943f\u9444\u944a\u944c\u9451\u9452\u9460\u9463\u9464\u946d\u9470\u9472\u9477\u947c\u947d\u947e\u947f\u9577\u9580\u9582\u9583\u9586\u9589\u958b\u958c\u958e\u958f\u9591\u9592\u9593\u9594\u9598\u95a1\u95a3\u95a4\u95a5\u95a8\u95a9\u95ab\u95ac\u95ad\u95b1\u95b6\u95b9\u95bb\u95bc\u95bd\u95be\u95bf\u95c3\u95c6\u95c8\u95ca\u95cb\u95cc\u95d0\u95d4\u95d5\u95d6\u95dc\u95de\u95e1\u95e2\u95e5\u9628\u962f\u9658\u965c\u965d\u9663\u9670\u9673\u9678\u967d\u9684\u9689\u968a\u968e\u9695\u969b\u96a8\u96aa\u96b1\u96b4\u96b8\u96bb\u96cb\u96d6\u96d9\u96db\u96dc\u96de\u96e2\u96e3\u96f2\u96fb\u9711\u9724\u9727\u973d\u9742\u9744\u9748\u975a\u975c\u9766\u9768\u978f\u97a6\u97c1\u97c3\u97c6\u97c9\u97cb\u97cc\u97d3\u97d9\u97dc\u97de\u97fb\u97ff\u9801\u9802\u9803\u9805\u9806\u9807\u9808\u980a\u980c\u980e\u980f\u9810\u9811\u9812\u9813\u9817\u9818\u981c\u9821\u9824\u9826\u982d\u9830\u9837\u9838\u9839\u983b\u9846\u984c\u984d\u984e\u984f\u9853\u9858\u9859\u985b\u985e\u9862\u9865\u9867\u986b\u986f\u9870\u9871\u9873\u9874\u98a8\u98ae\u98af\u98b1\u98b3\u98b6\u98ba\u98bc\u98c4\u98c6\u98db\u98e2\u98e9\u98ea\u98eb\u98ed\u98ef\u98f2\u98f4\u98fc\u98fd\u98fe\u9903\u9905\u9909\u990a\u990c\u9911\u9912\u9913\u9918\u991a\u991b\u991e\u9921\u9928\u9933\u9935\u993c\u993d\u993e\u993f\u9943\u9945\u9948\u9949\u994b\u994c\u9951\u9952\u9957\u995c\u995e\u99ac\u99ad\u99ae\u99b1\u99b3\u99b4\u99c1\u99d0\u99d1\u99d2\u99d4\u99d5\u99d8\u99d9\u99db\u99dd\u99df"
        + "\u99e2\u99ed\u99f1\u99ff\u9a01\u9a05\u9a0d\u9a0e\u9a0f\u9a16\u9a19\u9a2b\u9a2d\u9a2e\u9a30\u9a36\u9a37\u9a38\u9a3e\u9a40\u9a41\u9a42\u9a43\u9a44\u9a45\u9a4a\u9a4d\u9a4f\u9a55\u9a57\u9a5a\u9a5b\u9a5f\u9a62\u9a64\u9a65\u9a6a\u9aaf\u9acf\u9ad2\u9ad4\u9ad5\u9ad6\u9aee\u9b06\u9b0d\u9b1a\u9b22\u9b25\u9b27\u9b28\u9b29\u9b2e\u9b31\u9b4e\u9b58\u9b5a\u9b6f\u9b74\u9b77\u9b90\u9b91\u9b92\u9b9a\u9b9e\u9baa\u9bab\u9bad\u9bae\u9bc0\u9bc1\u9bc7\u9bc9\u9bca\u9bd4\u9bd6\u9bdb\u9be1\u9be2\u9be4\u9be7\u9be8\u9bea\u9beb\u9bf0\u9bfd\u9c08\u9c09\u9c0d\u9c12\u9c13\u9c23\u9c25\u9c28\u9c29\u9c2d\u9c31\u9c32\u9c33\u9c37\u9c39\u9c3b\u9c3e\u9c48\u9c49\u9c52\u9c54\u9c56\u9c57\u9c58\u9c5f\u9c67\u9c6d\u9c77\u9c78\u9c7a\u9ce5\u9ce7\u9ce9\u9cf3\u9cf4\u9cf6\u9d06\u9d07\u9d09\u9d15\u9d1b\u9d1d\u9d1f\u9d23\u9d26\u9d28\u9d2f\u9d30\u9d3b\u9d3f\u9d42\u9d51\u9d52\u9d53\u9d5c\u9d5d\u9d60\u9d61\u9d6a\u9d6c\u9d6f\u9d72\u9d87\u9d89\u9d98\u9d9a\u9da9\u9daf\u9db1\u9db4\u9dbb\u9dbc\u9dbf\u9dc2\u9dd3\u9dd7\u9dd9\u9dda\u9de5\u9de6\u9def\u9df2\u9df3\u9df4\u9df8\u9df9\u9dfa\u9e15\u9e1a\u9e1b\u9e1d\u9e1e\u9e75\u9e79\u9e7a\u9e7c\u9e7d\u9e97\u9ea5\u9ea9\u9eb5\u9ebc\u9ec3\u9ecc\u9ede\u9ee8\u9ef2\u9ef4\u9ef7\u9efd\u9eff\u9f07\u9f09\u9f15\u9f34\u9f4a\u9f4b\u9f4f\u9f52\u9f54\u9f59\u9f5c\u9f5f\u9f60\u9f61\u9f63\u9f66\u9f67\u9f6a\u9f6c\u9f72\u9f77\u9f8d\u9f90\u9f94\u9f95\u9f9c\uf901\uf904\uf905\uf906\uf909\uf90a\uf90b\uf90c\uf911\uf912\uf915\uf916\uf917\uf918\uf919\uf91c\uf925\uf928\uf929\uf92a\uf92b\uf92e\uf934\uf937\uf938\uf93b\uf940"
        + "\uf943\uf946\uf947\uf949\uf94e\uf94f\uf951\uf952\uf953\uf955\uf958\uf959\uf95e\uf960\uf961\uf963\uf965\uf967\uf968\uf96a\uf96c\uf96d\uf971\uf972\uf973\uf974\uf975\uf976\uf977\uf97a\uf97c\uf97e\uf981\uf983\uf989\uf98a\uf98e\uf99c\uf99d\uf99e\uf99f\uf9a0\uf9a2\uf9a3\uf9a4\uf9a8\uf9a9\uf9ac\uf9ad\uf9af\uf9b0\uf9b2\uf9b5\uf9b7\uf9ba\uf9bb\uf9bc\uf9bd\uf9be\uf9c0\uf9c2\uf9c6\uf9c9\uf9ca\uf9cb\uf9cc\uf9cd\uf9ce\uf9d1\uf9d2\uf9d8\uf9da\uf9db\uf9dc\uf9dd\uf9de\uf9df\uf9e0\uf9e1\uf9e2\uf9e3\uf9e4\uf9e5\uf9e6\uf9e9\uf9eb\uf9ec\uf9ed\uf9f3\uf9f4\uf9f5\uf9f7\uf9f8\uf9f9\uf9fb\uf9fd\uf9fe\uf9ff\ufa00\ufa01\ufa02\ufa03\ufa04\ufa05\ufa06\ufa08\ufa09\ufa0b\ufa0c\ufa12\ufa17\ufa19\ufa1a\ufa1b\ufa1c\ufa1d\ufa1e\ufa25\ufa26";

    private const string SimpChars =
        "\u4e22\u5e76\u4e71\u4e98\u4e9a\u6c72\u592b\u4f2b\u5e03\u5360\u5f8a\u5e76\u6765\u4ed1\u4fa3\u5c40\u4fe3\u7cfb\u4fa0\u4f25\u4fe9\u4ed3\u4e2a\u4eec\u5e78\u4eff\u4f26\u4f1f\u4fa7\u4fa6\u54b1\u4f2a\u6770\u4f27\u4f1e\u5907\u5bb6\u4f63\u506c\u4f20\u4f1b\u503a\u4f24\u503e\u507b\u4ec5\u622e\u4f65\u4fa8\u4ec6\u4fa5\u507e\u96c7\u4ef7\u4eea\u4fac\u4ebf\u5f53\u4fa9\u4fed\u50a7\u4fe6\u4faa\u5c3d\u507f\u4f18\u50a8\u4fea\u7f57\u50a9\u50a5\u4fe8\u51f6\u5151\u513f\u5156\u5185\u4e24\u518c\u80c4\u5e42\u51c0\u51bb\u51db\u51ef\u522b\u5220\u522d\u5219\u514b\u5239\u521a\u5265\u5250\u5240\u521b\u94f2\u5212\u5267\u5218\u523d\u523f\u5251\u5242\u5321\u52b2\u52a8\u52d6\u52a1\u52cb\u80dc\u52b3\u52bf\u79ef\u527f\u52a2\u52b1\u529d\u5300\u5326\u6c47\u532e\u533a\u534f\u6064\u5374\u538d\u538c\u5389\u53a3\u53c2\u4e1b\u5bf8\u5434\u5450\u5415\u5c3a\u5459\u5458\u5457\u5ff5\u95ee\u54d1\u542f\u8854\u5524\u4e27\u5403\u4e54\u5355\u54df\u545b\u556c\u5417\u545c\u5522\u54d4\u53f9\u55bd\u5455\u5567\u5c1d\u551b\u54d7\u5520\u5578\u53fd\u54d3\u5452\u6076\u5618\u54d2\u54dd\u54d5\u55f3\u54d9\u55b7\u5428\u5f53\u549b\u5413\u54dc\u565c\u556e\u54bd\u5456\u5499\u5411\u55be\u4e25\u5624\u556d\u55eb\u56a3\u5181\u5453\u7f57\u82cf\u5631\u56f1\u56f5\u56fd\u56f4\u56ed\u5706\u56fe\u56e2\u57a7\u57ad\u6267\u575a\u57a9\u57da\u5c27\u62a5\u573a\u78b1\u5757\u8314\u57b2\u57d8\u6d82\u575e\u57d9\u5c18\u5811\u57ab\u5892\u5760\u5815\u575f\u5899\u57a6\u575b\u57d9\u538b\u5792\u5739\u5786\u574f\u5784\u575c\u575d\u58ee\u58f6\u5bff\u591f\u68a6\u5939\u5942"
        + "\u5965\u5941\u593a\u594b\u5986\u4f60\u59d7\u5978\u4f84\u5a31\u5a04\u5987\u5a05\u5a32\u59ab\u5aaa\u5988\u59aa\u59a9\u5a34\u5a06\u5a75\u5a07\u5af1\u8885\u5ad2\u5b37\u5ad4\u5a74\u5a76\u5a18\u5a08\u5b59\u5b66\u5b6a\u5bab\u5bdd\u5b9e\u5b81\u5ba1\u5199\u5bbd\u5ba0\u5b9d\u5c06\u4e13\u5bfb\u5bf9\u5bfc\u5c34\u5c4a\u5c49\u6249\u5c61\u5c42\u5c66\u5c5e\u5188\u8fe2\u5c98\u5c9b\u5ce1\u5d03\u5c97\u4ed1\u5cbd\u5ce5\u5d5b\u5c9a\u5ca9\u5d5d\u5d2d\u5c96\u5d02\u5ce4\u5cc4\u5d58\u5cad\u5c7f\u5cb3\u5cbf\u6f13\u5ce6\u5dc5\u5ca9\u5def\u537a\u5e05\u5e08\u5e10\u5e26\u5e27\u5e0f\u5e3c\u5e3b\u5e1c\u5e01\u5e2e\u5e31\u5e72\u51e0\u4ec4\u5e93\u5395\u53a2\u53a9\u53a6\u53a8\u53ae\u5e99\u5382\u5e91\u5e9f\u5e7f\u5eea\u5e90\u75c8\u5385\u5f11\u540a\u5f2a\u5f20\u5f3a\u522b\u5f39\u5f3a\u5f25\u5f2f\u6c47\u5f66\u96d5\u4f5b\u5f84\u4ece\u5f95\u590d\u65c1\u5f7b\u6052\u803b\u60a6\u6005\u95f7\u51c4\u6076\u607c\u607d\u607b\u7231\u60ec\u60ab\u6006\u607a\u5ffe\u6817\u6bb7\u6001\u6120\u60e8\u60ed\u6078\u60ef\u6004\u6002\u8651\u60ad\u5e86\u621a\u5fe7\u60eb\u601c\u51ed\u6126\u60ee\u6124\u60af\u6003\u5baa\u5fc6\u6073\u5e94\u603f\u6aa9\u8499\u603c\u61d1\u6079\u60e9\u61d2\u6000\u60ac\u5fcf\u60e7\u6151\u604b\u6206\u94ba\u620b\u6217\u622c\u6218\u620f\u6237\u4ec2\u53c9\u6266\u62b5\u62da\u64e6\u6b92\u66f3\u629b\u5c40\u631f\u625e\u820d\u626a\u5377\u626b\u62a1\u6323\u6302\u91c7\u62e3\u626c\u6362\u6325\u80cc\u6784\u635f\u6447\u6363\u64c0\u62a2\u63b4\u63bc\u6402\u631a\u62a0\u629f\u63ba\u635e\u6491\u6320\u637b\u6322\u63b8\u63b8\u62e8\u629a"
        + "\u6251\u63ff\u631e\u631d\u6361\u62e5\u63b3\u62e9\u51fb\u6321\u62c5\u636e\u6324\u6363\u62df\u6448\u62e7\u6401\u63b7\u6269\u64b7\u6446\u64de\u64b8\u6270\u6445\u64b5\u62e2\u62e6\u6484\u6400\u64ba\u643a\u6444\u6512\u631b\u644a\u6405\u63fd\u8003\u8d25\u53d9\u654c\u6570\u655b\u6bd9\u6593\u65a9\u65ad\u65d7\u65f6\u664b\u663c\u66e6\u6655\u6656\u9633\u7545\u6682\u6635\u4e86\u6654\u5386\u6619\u6653\u66a7\u65f7\u6652\u4e66\u4f1a\u80e7\u672f\u572c\u4e1c\u6800\u62d0\u6805\u6746\u6800\u6761\u67ad\u5f03\u67a8\u67a3\u680b\u6808\u6816\u6860\u6768\u67ab\u6862\u4e1a\u6781\u5e72\u6769\u8363\u6864\u76d8\u6784\u67aa\u6760\u6920\u6901\u6868\u6869\u4e50\u679e\u6881\u697c\u6807\u67a2\u6837\u6734\u6811\u6866\u6861\u6865\u673a\u692d\u6a2a\u6aa9\u67fd\u6863\u6867\u68c0\u6a2f\u53f0\u69df\u67e0\u69db\u67dc\u6a79\u6988\u6809\u691f\u6a7c\u680e\u6a71\u69e0\u680c\u67a5\u6987\u680a\u6989\u68c2\u6a31\u680f\u6743\u6924\u683e\u6984\u68c2\u94a6\u53f9\u6b27\u6b24\u6b22\u5c81\u5386\u5f52\u6b81\u6b8b\u6b92\u6b87\u6b9a\u6b93\u6ba1\u6b7c\u6740\u58f3\u6bc1\u6bb4\u6bcb\u7403\u6bf5\u6be1\u6c07\u6c14\u6c22\u6c29\u6c32\u6cdb\u4e38\u6cdb\u6c61\u51b3\u6ca1\u51b2\u51b5\u6cc4\u6c79\u91cc\u6d43\u6cfe\u51c9\u51c4\u6cea\u6e0c\u51c0\u6ca6\u6e0a\u6d9e\u6d45\u6da3\u51cf\u6da1\u6d4b\u6d51\u51d1\u6d48\u6d8c\u6c64\u6ca9\u51c6\u6c9f\u6e29\u6e7f\u6ca7\u706d\u6da4\u8365\u6caa\u6ede\u6e17\u5364\u6d52\u6eda\u6ee1\u6e14\u6ca4\u6c49\u6d9f\u6e0d\u6da8\u6e10\u6d46\u988d\u6cfc\u6d01\u6f5c\u6cfb\u6da6\u6d54\u6e83\u6ed7\u6da0\u6da9\u6d47\u6d9d\u6da7"
        + "\u6e11\u6cfd\u6cf6\u6d4d\u6dc0\u6d4a\u6d53\u6e7f\u6cde\u8499\u6d4e\u6d9b\u6ee5\u6f4d\u6ee8\u6e85\u6cfa\u6ee4\u6ee2\u6e0e\u6cfb\u6e16\u6d4f\u6fd2\u6cf8\u6ca5\u6f47\u6f46\u6cf7\u6fd1\u5f25\u6f4b\u6f9c\u6ca3\u6ee0\u6d12\u6f13\u6ee9\u704f\u6e7e\u6ee6\u707e\u4e3a\u4e4c\u70c3\u65e0\u70bc\u709c\u70df\u8315\u7115\u70e6\u7080\u8367\u709d\u70ed\u70bd\u70e8\u7130\u706f\u7096\u78f7\u70e7\u70eb\u7116\u8425\u707f\u6bc1\u70db\u70e9\u70ec\u7118\u70c1\u7089\u70c2\u4e89\u7237\u5c14\u5899\u724d\u762a\u62b5\u7275\u8366\u7281\u728a\u727a\u72b6\u72ed\u72c8\u72f0\u72b9\u72f2\u72f1\u72ee\u5956\u72ec\u72ef\u7303\u7315\u72de\u83b7\u730e\u72b7\u517d\u736d\u732e\u7315\u7321\u5179\u73cf\u4f69\u73b0\u73d0\u73f2\u73ae\u7410\u7476\u83b9\u739b\u7405\u740f\u7391\u7477\u73af\u73ba\u743c\u73d1\u748e\u9576\u74d2\u74ef\u74ee\u4ea7\u82cf\u4ea9\u6bd5\u753b\u7572\u5f02\u5f53\u7574\u53e0\u75f1\u75c9\u9178\u9ebb\u9ebb\u75f9\u75af\u75a1\u75ea\u7617\u75ae\u759f\u7618\u7597\u75e8\u75eb\u7605\u75a0\u762a\u75f4\u75d2\u7596\u75c7\u765e\u7663\u763f\u763e\u75c8\u762b\u766b\u53d1\u7691\u75b1\u76b2\u76b1\u96b3\u76d7\u76cf\u5c3d\u76d1\u76d8\u5362\u8361\u7726\u4f17\u56f0\u7741\u7750\u777e\u772f\u7792\u4e86\u7751\u8499\u80e7\u77a9\u77eb\u70ae\u6731\u7856\u7817\u781a\u7855\u7800\u786e\u7801\u7816\u789c\u789b\u77f6\u7857\u7840\u788d\u77ff\u783a\u783e\u77fe\u783b\u7946\u53ea\u4f51\u79d8\u7984\u7978\u796f\u5fa1\u7985\u793c\u7962\u7977\u79c3\u7c7c\u7a0e\u79c6\u68f1\u7980\u79cd\u79f0\u8c37\u7a23\u79ef\u9896\u7a51\u79fd\u7a33\u83b7\u7a9d"
        + "\u6d3c\u7a77\u7a91\u7aad\u7aa5\u7a9c\u7a8d\u7aa6\u7a83\u7ade\u7b47\u7b14\u7b0b\u7b15\u7b85\u4e2a\u7b3a\u7b5d\u8282\u8303\u7b51\u7ba7\u7b71\u7b03\u7b5b\u7b5a\u7ba6\u7bd3\u84d1\u7baa\u7b80\u7bd1\u7bab\u6a90\u7b7e\u5e18\u7bee\u7b79\u85e4\u7ba8\u7c41\u7b3c\u7b7e\u9fa0\u7b3e\u7c16\u7bf1\u7ba9\u5401\u7ca4\u7cc1\u7caa\u998d\u7cae\u56e2\u7c9d\u7c74\u7c9c\u7ea0\u7eaa\u7ea3\u7ea6\u7ea2\u7ea1\u7ea5\u7ea8\u7eab\u7eb9\u7eb3\u7ebd\u7ebe\u7eaf\u7eb0\u7eb1\u7eb8\u7ea7\u7eb7\u7ead\u7eba\u7ec6\u7ec2\u7ec1\u7ec5\u7ecd\u7ec0\u7ecb\u7ed0\u7ecc\u7ec8\u5f26\u7ec4\u7eca\u7ed7\u7ed3\u7edd\u7ee6\u7ede\u7edc\u7eda\u7ed9\u7ed2\u7edf\u4e1d\u7ee6\u7ee2\u7ed1\u7ee1\u7ee0\u7ee8\u7ee5\u7ecf\u7efc\u7f0d\u7eff\u7ef8\u7efb\u7ef6\u7ef4\u7efe\u7eb2\u7f51\u7f00\u5f69\u7eb6\u7efa\u7eee\u7efd\u7ef0\u7eeb\u7ef5\u7ef2\u7f01\u7d27\u7eef\u7eea\u7f03\u7f04\u7f02\u7ebf\u7f09\u7f0e\u7f14\u7f17\u7f18\u7f0c\u7f16\u7f13\u7f05\u7eac\u7f11\u7f08\u7ec3\u7f0f\u7f07\u81f4\u8426\u7f19\u7f22\u7f12\u7ec9\u7f23\u7ee6\u7f1a\u7f1c\u7f1f\u7f1b\u53bf\u7f1d\u7f21\u7f29\u6f14\u7eb5\u7f27\u7f1a\u7ea4\u7f26\u7d77\u7f15\u7f25\u603b\u7ee9\u7ef7\u7f2b\u7f2a\u8941\u7f2f\u7ec7\u7f2e\u7f2d\u7ed5\u7ee3\u7f0b\u7ef3\u7ed8\u7cfb\u8327\u7f33\u7f32\u7f34\u7ece\u7ee7\u7f24\u7f31\u7f2c\u7ea9\u7eed\u7d2f\u7f20\u7f28\u624d\u7ea4\u7f35\u7f06\u94b5\u575b\u7f42\u7f5a\u9a82\u7f62\u7f57\u7f74\u7f81\u8288\u7f9f\u7fa1\u4e49\u4e60\u7fd8\u7aef\u8027\u5723\u95fb\u8054\u806a\u58f0\u8038\u8069\u8042\u804c\u804d\u542c\u804b\u8083\u80c1\u8109\u80eb\u5507\u7743\u4fee\u8131"
        + "\u80c0\u80be\u8136\u8111\u80bf\u811a\u80a0\u817d\u80a4\u80f6\u817b\u80c6\u810d\u8113\u8138\u8110\u8191\u814a\u80ea\u810f\u8114\u5367\u4e34\u53f0\u4e0e\u5174\u4e3e\u65e7\u8231\u6a79\u8223\u8230\u823b\u8270\u8273\u8279\u82c4\u520d\u82ce\u82df\u5179\u8346\u5e84\u830e\u835a\u82cb\u534e\u5eb5\u82cc\u83b1\u4e07\u83b4\u53f6\u836d\u7740\u82c7\u836f\u8364\u83b3\u8385\u82cd\u836a\u76d6\u83b2\u82c1\u835c\u83f1\u535c\u848c\u848b\u8471\u8311\u836b\u8368\u8487\u835e\u82b8\u83b8\u835b\u8489\u8361\u829c\u8427\u84e3\u835f\u84df\u8297\u59dc\u8537\u83b6\u8350\u69c1\u8428\u8360\u84dd\u8369\u827a\u836f\u85ae\u82c8\u85af\u853c\u853a\u8572\u82a6\u82cf\u8574\u82f9\u8616\u85d3\u8539\u830f\u5170\u84e0\u841d\u5904\u865a\u864f\u53f7\u4e8f\u86f1\u8715\u86ac\u8680\u867e\u8717\u86f3\u8682\u8424\u877c\u86f0\u8748\u866e\u8749\u86f2\u866b\u86cf\u8681\u8747\u867f\u86f4\u877e\u869d\u8721\u86ce\u86ca\u8695\u86ee\u8511\u672f\u536b\u51b2\u53ea\u886e\u8885\u91cc\u8865\u88c5\u91cc\u5236\u590d\u88e4\u88e2\u891b\u4eb5\u8884\u88e3\u88c6\u8934\u889c\u6446\u886c\u88ad\u6838\u89c1\u89c4\u89c5\u89c6\u89c7\u89cb\u89ce\u4eb2\u89ca\u89cf\u89d0\u89d1\u89c9\u89c8\u89cc\u89c2\u7b4b\u89de\u89ef\u89e6\u8ba2\u8ba3\u8ba1\u8baf\u8ba7\u8ba8\u8ba6\u8bad\u8baa\u8bab\u6258\u8bb0\u8bb9\u8bb6\u8bbc\u6b23\u8bc0\u8bb7\u8bbf\u8bbe\u8bb8\u8bc9\u8bc3\u8bca\u6ce8\u8bc1\u8bc2\u8bcb\u8bb5\u8bc8\u8bd2\u8bcf\u8bc4\u8bce\u8bc5\u8bcd\u548f\u8be9\u8be2\u8be3\u8bd5\u8bd7\u8be7\u8bdf\u8be1\u8be0\u8bd8\u8bdd\u8be5\u8be6\u8bdc\u8bd9\u8bd6\u8bd4\u8bdb\u8bd3"
        + "\u5938\u5fd7\u8ba4\u8bf3\u8bf6\u8bde\u8bf1\u8bee\u8bed\u8bda\u8beb\u8bec\u8bef\u8bf0\u8bf5\u8bf2\u8bf4\u8c01\u8bfe\u8c07\u8bfd\u8c0a\u8c03\u8c04\u8c06\u8c08\u8bff\u8bf7\u8be4\u8bf9\u8bfc\u8c05\u8bba\u8c02\u8c00\u8c0d\u8c1d\u8be8\u8c14\u8c1b\u8c10\u8c0f\u8c15\u8c18\u8bb3\u8c19\u8c0c\u8bbd\u8bf8\u8c1a\u8c16\u8bfa\u8c0b\u8c12\u8c13\u8a8a\u8bcc\u8c0e\u8c1c\u8c27\u8c11\u8c21\u8c24\u8c26\u8c25\u8bb2\u8c22\u8c23\u8c1f\u8c2a\u8c2c\u8bb4\u8c28\u8c29\u8bc1\u8c32\u8ba5\u8c2e\u8bc6\u8c2f\u8c2d\u8c31\u566a\u8c35\u8bd1\u8bae\u8c34\u62a4\u8a89\u8bfb\u53d8\u96e0\u8c17\u8ba9\u8c30\u8c36\u8d5e\u8c20\u8c33\u5c82\u7ad6\u4e30\u8273\u732a\u72f8\u732b\u8d1d\u8d1e\u8d1f\u8d22\u8d21\u8d2b\u8d27\u8d29\u8d2a\u8d2f\u8d23\u8d2e\u8d33\u8d40\u8d30\u8d35\u8d2c\u4e70\u8d37\u8d36\u8d39\u8d34\u8d3b\u8d38\u8d3a\u8d32\u8d42\u8d41\u8d3f\u8d45\u8d44\u8d3e\u8d3c\u8d48\u8d4a\u5bbe\u8d47\u8d49\u8d50\u8d4f\u8d54\u8d53\u8d24\u5356\u8d31\u8d4b\u8d55\u8d28\u8d26\u8d4c\u8d56\u8d5a\u8d59\u8d2d\u8d5b\u8d5c\u8d3d\u8d58\u8d60\u8d5e\u8d61\u8d62\u8d46\u8d43\u8d4e\u8d5d\u8d63\u8d76\u8d75\u8d8b\u8db1\u8ff9\u5c40\u8df5\u8737\u78b0\u8e0a\u8dc4\u8df8\u8dd6\u8e52\u8e2a\u8df7\u8db8\u8e0c\u8dfb\u8dc3\u8e2f\u8dde\u8e2c\u8e70\u8df9\u8e51\u8e7f\u8e9c\u8e8f\u8eaf\u8f66\u8f67\u8f68\u519b\u8f69\u8f6b\u8f6d\u8f6f\u8f78\u8f74\u8f75\u8f7a\u8f72\u8f76\u8f7c\u8f83\u8f82\u8f81\u8f7d\u8f7e\u8f84\u633d\u8f85\u8f7b\u8f86\u8f8e\u8f89\u8f8b\u8f8d\u8f8a\u8f87\u8f88\u8f6e\u8f91\u8f8f\u8f93\u8f90\u8f97\u8206\u6bc2\u8f96\u8f95\u8f98\u8f6c\u8f99\u8f7f\u8f9a"
        + "\u8f70\u8f94\u8f79\u8f73\u529e\u8f9e\u8fab\u8fa9\u519c\u8fe4\u56de\u4e43\u8ff3\u8fd9\u8fde\u5468\u8fdb\u6e38\u8fd0\u8fc7\u8fbe\u8fdd\u9065\u900a\u9012\u8fdc\u9002\u8fdf\u8fc1\u9009\u9057\u8fbd\u8fc8\u8fd8\u8fe9\u8fb9\u903b\u9026\u5408\u90cf\u90ae\u90d3\u4e61\u90b9\u90ac\u90e7\u9093\u90d1\u90bb\u90f8\u90ba\u90d0\u909d\u90e6\u814c\u4e11\u915d\u533b\u9171\u917f\u8845\u917e\u917d\u91ca\u5398\u9486\u9487\u948c\u948a\u9489\u948b\u9488\u9493\u9490\u6263\u948f\u9492\u948e\u9497\u948d\u9495\u94af\u94ab\u94ad\u94a0\u949d\u94a4\u94a3\u949e\u94ae\u94a7\u9499\u94ac\u949b\u94aa\u94cc\u94c8\u94b6\u94c3\u94b4\u94b9\u94cd\u94b0\u94b8\u94c0\u94bf\u94be\u949c\u94bb\u94ca\u94c9\u5228\u94cb\u94c2\u94b3\u94c6\u94c5\u94ba\u94a9\u94b2\u94bc\u94bd\u94f0\u94d2\u94ec\u94ea\u94f6\u94f3\u94dc\u94e3\u94e8\u94e2\u94ed\u94eb\u8854\u94d1\u94f7\u94f1\u94df\u94f5\u94e5\u94d5\u94ef\u94d0\u710a\u9510\u9500\u9508\u9511\u9509\u94dd\u9512\u950c\u94a1\u94e4\u94d7\u950b\u950a\u9513\u9504\u9514\u9507\u94fa\u94d6\u9506\u9502\u94fd\u952f\u94a2\u951e\u5f55\u9516\u9529\u9525\u9515\u951f\u9524\u9531\u94ee\u951b\u952c\u952d\u94b1\u9526\u951a\u9521\u9522\u9519\u9530\u8868\u94fc\u9494\u9534\u94fe\u9505\u9540\u9537\u94e1\u953b\u9538\u9532\u9539\u953e\u952e\u9536\u9517\u953a\u9541\u9551\u7194\u9501\u67aa\u9549\u94a8\u84e5\u954f\u94e0\u94e9\u953c\u9550\u9547\u9552\u954d\u9553\u955e\u955f\u94fe\u9546\u9559\u955d\u94ff\u9535\u9557\u9558\u955b\u94f2\u955c\u9556\u9542\u933e\u94e7\u9564\u956a\u9508\u94d9\u94e3\u94f4\u9563\u94f9\u9566"
        + "\u9561\u949f\u956b\u9568\u9544\u954c\u9570\u956f\u956d\u94c1\u94ce\u94db\u94bd\u9571\u94f8\u956c\u9554\u76d1\u9274\u94c4\u9573\u5228\u9567\u94a5\u9576\u954a\u9523\u94bb\u92ae\u51ff\u957f\u95e8\u95e9\u95ea\u95eb\u95ed\u5f00\u95f6\u95f3\u95f0\u95f2\u95f2\u95f4\u95f5\u95f8\u9602\u9601\u5408\u9600\u95fa\u95fd\u9603\u9606\u95fe\u9605\u960a\u9609\u960e\u960f\u960d\u9608\u960c\u9612\u677f\u95f1\u9614\u9615\u9611\u9617\u9616\u9619\u95ef\u5173\u961a\u9610\u8f9f\u95fc\u5384\u5740\u9649\u9655\u9655\u9635\u9634\u9648\u9646\u9633\u5824\u9667\u961f\u9636\u9668\u9645\u968f\u9669\u9690\u9647\u96b6\u53ea\u96bd\u867d\u53cc\u96cf\u6742\u9e21\u79bb\u96be\u4e91\u7535\u6cbe\u6e9c\u96fe\u9701\u96f3\u972d\u7075\u9753\u9759\u817c\u9765\u5de9\u79cb\u7f30\u9791\u5343\u97af\u97e6\u97e7\u97e9\u97ea\u97ec\u97eb\u97f5\u54cd\u9875\u9876\u9877\u9879\u987a\u9878\u987b\u987c\u9882\u9880\u9883\u9884\u987d\u9881\u987f\u9887\u9886\u988c\u9889\u9890\u988f\u5934\u988a\u9894\u9888\u9893\u9891\u9897\u9898\u989d\u989a\u989c\u989b\u613f\u98a1\u98a0\u7c7b\u989f\u98a2\u987e\u98a4\u663e\u98a6\u9885\u989e\u98a7\u98ce\u98d1\u98d2\u53f0\u522e\u98d3\u626c\u98d5\u98d8\u98d9\u98de\u9965\u9968\u996a\u996b\u996c\u996d\u996e\u9974\u9972\u9971\u9970\u997a\u997c\u9977\u517b\u9975\u997d\u9981\u997f\u4f59\u80b4\u9984\u996f\u9985\u9986\u9967\u5582\u9969\u9988\u998f\u998a\u998d\u9992\u9990\u9991\u9988\u9994\u9965\u9976\u98e8\u990d\u998b\u9a6c\u9a6d\u51af\u9a6e\u9a70\u9a6f\u9a73\u9a7b\u9a7d\u9a79\u9a75\u9a7e\u9a80\u9a78\u9a76\u9a7c\u9a77"
        + "\u9a88\u9a87\u9a86\u9a8f\u9a8b\u9a93\u9a92\u9a91\u9a90\u9a9b\u9a97\u9a9e\u9a98\u9a9d\u817e\u9a7a\u9a9a\u9a9f\u9aa1\u84e6\u9a9c\u9a96\u9aa0\u9aa2\u9a71\u9a85\u9a81\u9aa3\u9a84\u9a8c\u60ca\u9a7f\u9aa4\u9a74\u9aa7\u9aa5\u9a8a\u80ae\u9ac5\u810f\u4f53\u9acc\u9acb\u53d1\u677e\u80e1\u987b\u9b13\u6597\u95f9\u54c4\u960b\u9604\u90c1\u9b49\u9b47\u9c7c\u9c81\u9c82\u9c7f\u9c90\u9c8d\u9c8b\u9c92\u9c95\u9c94\u9c9b\u9c91\u9c9c\u9ca7\u9ca0\u9ca9\u9ca4\u9ca8\u9cbb\u9cad\u9cb7\u9cb1\u9cb5\u9cb2\u9cb3\u9cb8\u9cae\u9cb0\u9cb6\u9cab\u9cbd\u9cc7\u9cc5\u9cc6\u9cc3\u9ca5\u9ccf\u9cce\u9cd0\u9ccd\u9ca2\u9ccc\u9cd3\u9ca6\u9ca3\u9cd7\u9cd4\u9cd5\u9cd6\u9cdf\u9cdd\u9cdc\u9cde\u9c9f\u9c8e\u9ce2\u9c9a\u9cc4\u9c88\u9ca1\u9e1f\u51eb\u9e20\u51e4\u9e23\u9e22\u9e29\u9e28\u9e26\u9e35\u9e33\u9e32\u9e31\u9e2a\u9e2f\u9e2d\u9e38\u9e39\u9e3f\u9e3d\u9e3a\u9e43\u9e46\u9e41\u9e48\u9e45\u9e44\u9e49\u9e4c\u9e4f\u9e4e\u9e4a\u9e2b\u9e51\u9e55\u9e57\u9e5c\u83ba\u9a9e\u9e64\u9e58\u9e63\u9e5a\u9e5e\u9e67\u9e25\u9e37\u9e68\u9e36\u9e6a\u9e69\u9e6b\u9e47\u9e47\u9e6c\u9e70\u9e6d\u9e2c\u9e66\u9e73\u9e42\u9e3e\u5364\u54b8\u9e7e\u7877\u76d0\u4e3d\u9ea6\u9eb8\u9762\u9ebd\u9ec4\u9ec9\u70b9\u515a\u9eea\u9709\u9ee9\u9efe\u9f0b\u9ccc\u9f0d\u51ac\u9f39\u9f50\u658b\u9f51\u9f7f\u9f80\u9f85\u9f87\u9f83\u9f86\u9f84\u51fa\u9f88\u556e\u9f8a\u9f89\u9f8b\u9f8c\u9f99\u5e9e\u9f9a\u9f9b\u9f9f\u66f4\u6ed1\u4e32\u53e5\u5951\u91d1\u5587\u5948\u87ba\u88f8\u6d1b\u70d9\u73de\u843d\u916a\u5375\u62c9\u5eca\u6717\u6d6a\u72fc\u51b7\u8001\u8def\u9732\u788c\u9e7f"
        + "\u5f04\u7262\u78ca\u96f7\u6f0f\u7d2f\u964b\u52d2\u808b\u51cc\u83f1\u9675\u4e39\u6012\u7387\u5317\u4fbf\u4e0d\u6ccc\u7d22\u585e\u7701\u8fb0\u6c88\u62fe\u82e5\u63a0\u7565\u4eae\u6881\u826f\u91cf\u5973\u65c5\u9ece\u529b\u5e74\u5217\u52a3\u54bd\u70c8\u88c2\u5ec9\u5ff5\u637b\u4ee4\u56f9\u601c\u73b2\u7f9a\u8046\u96f6\u4f8b\u91b4\u4e86\u50da\u5bee\u5c3f\u6599\u71ce\u84fc\u962e\u67f3\u6d41\u6e9c\u7409\u7559\u786b\u516d\u622e\u5f8b\u6817\u7387\u9686\u5229\u540f\u5c65\u6613\u674e\u68a8\u6ce5\u7406\u75e2\u7f79\u91cc\u533f\u6eba\u541d\u9e9f\u6797\u6dcb\u7acb\u7b20\u7c92\u7099\u4ec0\u8336\u523a\u5207\u5ea6\u62d3\u7cd6\u5b85\u6d1e\u66b4\u884c\u964d\u5ed3\u5140\u6674\u76ca\u795e\u7965\u798f\u9756\u7cbe\u7fbd\u9038\u90fd";

    private static readonly Dictionary<char, char> TradToSimp;
    private static string[] VariantMarkersCompact = new string[0];
    private static HashSet<string> PureVariantLabels = new HashSet<string>(StringComparer.Ordinal);

    static SongMatchRanker()
    {
        TradToSimp = new Dictionary<char, char>(TradChars.Length);
        for (var i = 0; i < TradChars.Length; i++) TradToSimp[TradChars[i]] = SimpChars[i];

        var compactList = new List<string>();
        PureVariantLabels = new HashSet<string>(StringComparer.Ordinal);
        AddVariantMarkers(CoverMarkers, compactList);
        AddVariantMarkers(DjMarkers, compactList);
        AddVariantMarkers(InstrumentalMarkers, compactList);
        AddVariantMarkers(LiveMarkers, compactList);
        VariantMarkersCompact = compactList.ToArray();
        PureVariantLabels.Add("翻唱版");
    }

    private static void AddVariantMarkers(string[] markers, List<string> compactList)
    {
        for (var i = 0; i < markers.Length; i++)
        {
            var c = Compact(markers[i].ToLowerInvariant());
            if (c.Length == 0) continue;
            if (!compactList.Contains(c)) compactList.Add(c);
            PureVariantLabels.Add(c);
        }
    }

    /// <summary>对任意平台的搜索候选做歌名/歌手相关性重排与错误歌手过滤。</summary>
    public static List<T> Rank<T>(string query, IList<T> candidates, Func<T, string> getName, Func<T, string> getArtist)
    {
        var result = new List<T>();
        if (candidates == null || candidates.Count == 0) return result;
        if (string.IsNullOrWhiteSpace(query))
        {
            for (var i = 0; i < candidates.Count; i++) result.Add(candidates[i]);
            return result;
        }

        var parsed = ParseQuery(query);
        var scored = new List<ScoredItem<T>>(candidates.Count);
        var anyMatchedArtist = false;

        for (var i = 0; i < candidates.Count; i++)
        {
            var item = candidates[i];
            if (item == null) continue;
            var s = ScoreCandidate(parsed, getName != null ? (getName(item) ?? "") : "", getArtist != null ? (getArtist(item) ?? "") : "", i, item);
            if (s.MatchedArtist) anyMatchedArtist = true;
            scored.Add(s);
        }

        if (scored.Count == 0) return result;

        // 1) 只要搜索结果中存在高置信命中「歌名+歌手」的候选，就严格只保留命中歌手的候选与整串精确歌名候选：
        //    既避免原唱在当前平台无版权/仅试听时跳过原唱去播第 2、3 名的无关翻唱，也不误删整串精确歌名原唱（如 Bad Guy）！
        if (anyMatchedArtist)
        {
            var filtered = new List<ScoredItem<T>>();
            for (var i = 0; i < scored.Count; i++)
            {
                if (scored[i].MatchedArtist || scored[i].WholeTitleExact) filtered.Add(scored[i]);
            }
            scored = filtered;
        }
        else if (parsed.HasExplicitSplit)
        {
            // 用户显式写了「歌名 - 歌手」或「歌名 / 歌手」，却没有任何一条命中歌手：
            // 放行整串恰好就是完整歌名（如本身含连字符或 by 的歌名）的候选，以及无缺失词的高分候选；否则返回空让 Auto 回退另一平台
            var filtered = new List<ScoredItem<T>>();
            for (var i = 0; i < scored.Count; i++)
            {
                if (scored[i].WholeTitleExact || (!scored[i].HasUnmatchedToken && scored[i].Score >= 130)) filtered.Add(scored[i]);
            }
            scored = filtered;
        }
        else if (parsed.Tokens.Length >= 2)
        {
            // 空格分隔的多词查询（如「晴天 周杰伦」），目标歌手完全不在候选里时不凑合播无关歌手，让 Auto 回退另一平台；
            // 但整串精确等于候选歌名的候选始终保留（防止纯多词歌名被误判为「歌名+歌手」后误删）。
            var filtered = new List<ScoredItem<T>>();
            for (var i = 0; i < scored.Count; i++)
            {
                if (!scored[i].HasUnmatchedToken || scored[i].WholeTitleExact) filtered.Add(scored[i]);
            }
            scored = filtered;
        }

        scored.Sort((a, b) =>
        {
            // 整串精确歌名优先于从局部切分猜测出的歌手匹配（如 Bad Guy 优先选 Bad Guy/Billie Eilish 而非 Bad/Guy）
            if (a.WholeTitleExact != b.WholeTitleExact) return a.WholeTitleExact ? -1 : 1;
            var cmp = b.Score.CompareTo(a.Score);
            return cmp != 0 ? cmp : a.OriginalIndex.CompareTo(b.OriginalIndex);
        });

        for (var i = 0; i < scored.Count; i++)
        {
            result.Add(scored[i].Item);
        }
        return result;
    }

    internal static ParsedQuery ParseQuery(string raw)
    {
        var q = new ParsedQuery { Raw = (raw ?? "").Trim() };
        var norm = NormalizeBasic(q.Raw);
        q.Norm = norm;
        q.Compact = Compact(norm);
        q.Tokens = SplitTokens(norm);

        var lowerRaw = ToHalfWidth(q.Raw).ToLowerInvariant();
        q.WantsCover = ContainsAnyMarker(lowerRaw, CoverMarkers);
        q.WantsDj = ContainsAnyMarker(lowerRaw, DjMarkers);
        q.WantsInstrumental = ContainsAnyMarker(lowerRaw, InstrumentalMarkers);
        q.WantsLive = ContainsAnyMarker(lowerRaw, LiveMarkers);

        // 显式分隔符：「歌名 - 歌手」「歌名 / 歌手」「歌名 by 歌手」
        var rawHalf = ToHalfWidth(q.Raw);
        var sepMatch = ExplicitSepPattern.Match(rawHalf);
        if (sepMatch.Success)
        {
            var left = rawHalf.Substring(0, sepMatch.Index).Trim();
            var right = rawHalf.Substring(sepMatch.Index + sepMatch.Length).Trim();
            if (left.Length > 0 && right.Length > 0)
            {
                q.HasExplicitSplit = true;
                q.ExplicitLeft = left;
                q.ExplicitRight = right;
            }
        }
        else
        {
            // 无空格紧凑横杠：「晴天-周杰伦」（至少一侧含非 ASCII 字符，避免误拆英文连字符词 lo-fi / x-ray）
            var dashMatch = CjkDashSplitPattern.Match(rawHalf);
            if (dashMatch.Success)
            {
                var left = dashMatch.Groups[1].Value.Trim();
                var right = dashMatch.Groups[2].Value.Trim();
                if (left.Length > 0 && right.Length > 0 && (HasNonAscii(left) || HasNonAscii(right)))
                {
                    q.HasExplicitSplit = true;
                    q.ExplicitLeft = left;
                    q.ExplicitRight = right;
                }
            }
        }

        return q;
    }

    private static ScoredItem<T> ScoreCandidate<T>(ParsedQuery q, string rawName, string rawArtist, int index, T item)
    {
        var nameHalf = ToHalfWidth(rawName ?? "");
        var artistHalf = ToHalfWidth(rawArtist ?? "");
        var normName = NormalizeBasic(nameHalf);
        var coreName = NormalizeBasic(StripBrackets(nameHalf));
        if (coreName.Length == 0) coreName = normName;
        var compactName = Compact(normName);
        var compactCore = Compact(coreName);

        var artistTokens = SplitArtists(artistHalf);
        var compactArtist = Compact(NormalizeBasic(artistHalf));

        // 1) 整串当歌名匹配
        var wholeTitleScore = ScoreTitleMatch(q.Norm, q.Compact, normName, coreName, compactName, compactCore);
        var wholeScore = wholeTitleScore * 1.5;

        // 2) 拆分（歌名 + 歌手）双向匹配
        var bestDualScore = -1.0;
        var bestArtistScore = 0.0;

        if (q.HasExplicitSplit)
        {
            TryEvalSplit(q.ExplicitLeft, q.ExplicitRight, normName, coreName, compactName, compactCore, artistTokens, compactArtist, false, ref bestDualScore, ref bestArtistScore);
            TryEvalSplit(q.ExplicitRight, q.ExplicitLeft, normName, coreName, compactName, compactCore, artistTokens, compactArtist, false, ref bestDualScore, ref bestArtistScore);
        }
        else if (q.Tokens.Length >= 2)
        {
            // 遍历所有连续两段切分，既支持「晴天 周杰伦」/「周杰伦 晴天」，也支持「I don't care Ed Sheeran」；
            // 无显式分隔符的空格猜测要求严格歌手匹配（strictArtist=true），避免把多词歌名的尾词误当歌手触发硬过滤
            for (var cut = 1; cut < q.Tokens.Length; cut++)
            {
                var left = JoinTokens(q.Tokens, 0, cut);
                var right = JoinTokens(q.Tokens, cut, q.Tokens.Length);
                TryEvalSplit(left, right, normName, coreName, compactName, compactCore, artistTokens, compactArtist, true, ref bestDualScore, ref bestArtistScore);
                TryEvalSplit(right, left, normName, coreName, compactName, compactCore, artistTokens, compactArtist, true, ref bestDualScore, ref bestArtistScore);
            }
        }

        var matchedArtist = bestDualScore >= 0 && bestArtistScore >= 60;
        var baseScore = matchedArtist ? Math.Max(bestDualScore, wholeScore) : wholeScore;

        // 3) 多词查询但未命中歌手时，检查是否有显著词既不在歌名也不在歌手里（典型：搜「晴天 周杰伦」但结果是「晴天 - 路人甲」）
        var hasUnmatchedToken = false;
        if (!matchedArtist && (q.HasExplicitSplit || q.Tokens.Length >= 2))
        {
            // 词存在性判定不能用「歌名|歌手」拼接串裸 IndexOf：否则查 IU 会在 Liu 内部子串命中误判未缺失
            Func<string, bool> tokenPresent = tok =>
                tok.Length > 0 &&
                (compactName.IndexOf(tok, StringComparison.Ordinal) >= 0 ||
                 ScoreArtistMatch(tok, artistTokens, compactArtist) > 0);
            if (q.HasExplicitSplit)
            {
                var cl = Compact(NormalizeBasic(q.ExplicitLeft));
                var cr = Compact(NormalizeBasic(q.ExplicitRight));
                var leftIn = tokenPresent(cl);
                var rightIn = tokenPresent(cr);
                if (!leftIn || !rightIn)
                {
                    hasUnmatchedToken = true;
                    baseScore -= 140;
                }
            }
            else
            {
                var missingCount = 0;
                for (var i = 0; i < q.Tokens.Length; i++)
                {
                    var tok = Compact(q.Tokens[i]);
                    if (tok.Length == 0) continue;
                    // 忽略用户主动输入的版本词（如 live / 翻唱），避免误判为缺失歌手
                    if (IsVariantWord(tok)) continue;
                    if (!tokenPresent(tok))
                    {
                        // 至少 2 字符或中文单字才算显著缺失词
                        if (tok.Length >= 2 || HasNonAscii(tok)) missingCount++;
                    }
                }
                if (missingCount > 0)
                {
                    hasUnmatchedToken = true;
                    baseScore -= 140 * missingCount;
                }
            }
        }

        // 4) 非期望版本降权（若用户主动搜了该版本，反而小幅加权）
        //    只扫描歌名原文，不扫歌手名：避免 DJ Okawari / DJ Snake 等 DJ 艺名被当作歌曲是 DJ 版而误降权
        var candLower = nameHalf.ToLowerInvariant();
        if (ContainsAnyMarker(candLower, InstrumentalMarkers))
            baseScore += q.WantsInstrumental ? 25 : -130;
        if (ContainsAnyMarker(candLower, CoverMarkers))
            baseScore += q.WantsCover ? 25 : -95;
        if (ContainsAnyMarker(candLower, DjMarkers))
            baseScore += q.WantsDj ? 25 : -90;
        if (ContainsAnyMarker(candLower, LiveMarkers))
            baseScore += q.WantsLive ? 25 : -35;

        // 分数本身只取决于查询与候选内容（不混入随排序位置变化的索引项），配合比较器 OriginalIndex 保底实现严格幂等
        return new ScoredItem<T>
        {
            Item = item,
            OriginalIndex = index,
            Score = baseScore,
            MatchedArtist = matchedArtist,
            WholeTitleExact = q.Compact.Length > 0 &&
                              (string.Equals(q.Compact, compactName, StringComparison.Ordinal) ||
                               string.Equals(q.Compact, compactCore, StringComparison.Ordinal)),
            HasUnmatchedToken = hasUnmatchedToken
        };
    }

    private static void TryEvalSplit(
        string titlePart, string artistPart,
        string normName, string coreName, string compactName, string compactCore,
        List<string> artistTokens, string compactArtist,
        bool strictArtist,
        ref double bestDualScore, ref double bestArtistScore)
    {
        var nt = NormalizeBasic(titlePart);
        var ct = Compact(nt);
        var na = NormalizeBasic(artistPart);
        var ca = Compact(na);
        if (ct.Length == 0 || ca.Length == 0) return;
        // 纯版本词（翻唱 / Live / Cover / 伴奏 / sped up 等）不能当歌手名去匹配「翻唱达人」之类的串烧艺人（精确集合判定，不误伤 DJ Okawari）
        if (IsPureVariantLabel(na)) return;

        var aScore = ScoreArtistMatch(ca, artistTokens, compactArtist);
        if (aScore < (strictArtist ? 90 : 60)) return;

        var tScore = ScoreTitleMatch(nt, ct, normName, coreName, compactName, compactCore);
        if (tScore < 55) return;

        var dual = tScore * 1.4 + aScore * 1.3 + 80;
        if (dual > bestDualScore)
        {
            bestDualScore = dual;
            bestArtistScore = aScore;
        }
    }

    private static double ScoreTitleMatch(
        string qNorm, string qCompact,
        string normName, string coreName, string compactName, string compactCore)
    {
        if (qCompact.Length == 0 || compactName.Length == 0) return 0;

        if (string.Equals(qCompact, compactName, StringComparison.Ordinal)) return 105;
        if (string.Equals(qCompact, compactCore, StringComparison.Ordinal)) return 100;

        if (compactCore.StartsWith(qCompact, StringComparison.Ordinal) || compactName.StartsWith(qCompact, StringComparison.Ordinal))
        {
            var ratio = (double)qCompact.Length / Math.Max(qCompact.Length, compactCore.Length);
            return 72 + 20 * ratio;
        }

        if (compactCore.IndexOf(qCompact, StringComparison.Ordinal) >= 0 || compactName.IndexOf(qCompact, StringComparison.Ordinal) >= 0)
        {
            var ratio = (double)qCompact.Length / Math.Max(qCompact.Length, compactCore.Length);
            return 52 + 24 * ratio;
        }

        if (qCompact.Length >= 2 && compactCore.Length >= 2 && qCompact.IndexOf(compactCore, StringComparison.Ordinal) >= 0)
        {
            var ratio = (double)compactCore.Length / qCompact.Length;
            return 45 + 30 * ratio;
        }

        // 多词英文歌名容错（如少了冠词/标点）
        var qToks = SplitTokens(qNorm);
        var cToks = SplitTokens(coreName);
        if (qToks.Length >= 2 && cToks.Length >= 2)
        {
            var matched = 0;
            for (var i = 0; i < qToks.Length; i++)
            {
                for (var j = 0; j < cToks.Length; j++)
                {
                    if (string.Equals(qToks[i], cToks[j], StringComparison.Ordinal))
                    {
                        matched++;
                        break;
                    }
                }
            }
            if (matched > 0)
            {
                var precision = (double)matched / cToks.Length;
                var recall = (double)matched / qToks.Length;
                return 75 * (0.6 * recall + 0.4 * precision);
            }
        }

        return 0;
    }

    private static double ScoreArtistMatch(string qArtistCompact, List<string> artistTokens, string compactArtist)
    {
        if (qArtistCompact.Length == 0 || (artistTokens.Count == 0 && compactArtist.Length == 0)) return 0;

        // 纯拉丁 2~3 字母短艺人名（IU / AK / AT 等）只认精确词匹配或紧贴中文后缀的前缀，禁止子串命中（防 IU 误中 Liu、AT 误中 feat）
        var allowSubstring = qArtistCompact.Length >= 4 || HasNonAscii(qArtistCompact);
        var best = 0.0;
        for (var i = 0; i < artistTokens.Count; i++)
        {
            var tok = artistTokens[i];
            if (tok.Length == 0) continue;
            if (string.Equals(qArtistCompact, tok, StringComparison.Ordinal)) return 100;

            if (!allowSubstring && qArtistCompact.Length >= 2 && tok.Length > qArtistCompact.Length &&
                tok.StartsWith(qArtistCompact, StringComparison.Ordinal) && tok[qArtistCompact.Length] > 127)
            {
                best = Math.Max(best, 96);
                continue;
            }

            if (allowSubstring && tok.Length >= 2)
            {
                if (tok.IndexOf(qArtistCompact, StringComparison.Ordinal) >= 0)
                    best = Math.Max(best, 76 + 16 * ((double)qArtistCompact.Length / tok.Length));
                else if (qArtistCompact.IndexOf(tok, StringComparison.Ordinal) >= 0)
                    best = Math.Max(best, 68 + 16 * ((double)tok.Length / qArtistCompact.Length));
            }
        }

        if (best < 60 && allowSubstring && qArtistCompact.Length >= 2 && compactArtist.IndexOf(qArtistCompact, StringComparison.Ordinal) >= 0)
        {
            best = Math.Max(best, 65);
        }

        return best;
    }

    internal static List<string> SplitArtists(string rawArtist)
    {
        var list = new List<string>();
        if (string.IsNullOrWhiteSpace(rawArtist)) return list;

        var half = ToHalfWidth(rawArtist);
        var featParts = FeatSplitPattern.Split(half);
        for (var s = 0; s < featParts.Length; s++)
        {
            var parts = featParts[s].Split(new[] { '/', ',', '、', '&', ';', '；', '+' }, StringSplitOptions.RemoveEmptyEntries);
            for (var i = 0; i < parts.Length; i++)
            {
                var p = parts[i].Trim();
                if (p.Length == 0) continue;

                var fullCompact = Compact(NormalizeBasic(p));
                if (fullCompact.Length > 0 && !list.Contains(fullCompact)) list.Add(fullCompact);

                // 括号外主名 + 括号内别名（如「冯沁苑(买辣椒也用券)」→ 同时识别「冯沁苑」和「买辣椒也用券」）
                var outer = Compact(NormalizeBasic(StripBrackets(p)));
                if (outer.Length > 0 && !list.Contains(outer)) list.Add(outer);

                var inners = ExtractBracketInners(p);
                for (var m = 0; m < inners.Count; m++)
                {
                    var innerCompact = Compact(NormalizeBasic(inners[m]));
                    if (innerCompact.Length > 0 && !list.Contains(innerCompact)) list.Add(innerCompact);
                }
            }
        }

        return list;
    }

    // 单遍 O(n) 括号扫描：剥离成对括号说明（如 (Live)、(翻唱)、[伴奏] 等），支持嵌套，未闭合括号段保留原文不做无界正则回溯
    internal static string StripBrackets(string text)
    {
        if (string.IsNullOrEmpty(text)) return "";
        var sb = new StringBuilder(text.Length);
        var depth = 0;
        var segStart = -1;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (IsOpenBracket(c))
            {
                if (depth == 0) segStart = i;
                depth++;
                continue;
            }
            if (IsCloseBracket(c) && depth > 0)
            {
                depth--;
                if (depth == 0)
                {
                    while (sb.Length > 0 && sb[sb.Length - 1] == ' ') sb.Length--;
                    sb.Append(' ');
                    segStart = -1;
                }
                continue;
            }
            if (depth == 0) sb.Append(c);
        }
        if (depth > 0 && segStart >= 0)
        {
            while (sb.Length > 0 && sb[sb.Length - 1] == ' ') sb.Length--;
            sb.Append(' ').Append(text.Substring(segStart));
        }
        return sb.ToString().Trim();
    }

    private static List<string> ExtractBracketInners(string text)
    {
        var list = new List<string>();
        if (string.IsNullOrEmpty(text)) return list;
        var sb = new StringBuilder();
        var depth = 0;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (IsOpenBracket(c))
            {
                if (depth > 0) sb.Append(c);
                depth++;
            }
            else if (IsCloseBracket(c) && depth > 0)
            {
                depth--;
                if (depth == 0)
                {
                    var inner = sb.ToString().Trim();
                    if (inner.Length > 0) list.Add(inner);
                    sb.Length = 0;
                }
                else
                {
                    sb.Append(c);
                }
            }
            else if (depth > 0)
            {
                sb.Append(c);
            }
        }
        return list;
    }

    private static bool IsOpenBracket(char c)
    {
        return c == '(' || c == '[' || c == '（' || c == '【' || c == '《' || c == '「' || c == '『';
    }

    private static bool IsCloseBracket(char c)
    {
        return c == ')' || c == ']' || c == '）' || c == '】' || c == '》' || c == '」' || c == '』';
    }

    internal static string NormalizeBasic(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";
        var half = ToHalfWidth(text).ToLowerInvariant();
        var sb = new StringBuilder(half.Length);
        var lastSpace = true;
        for (var i = 0; i < half.Length; i++)
        {
            var c = half[i];
            if (c >= 0x2E80)
            {
                char folded;
                if (TradToSimp.TryGetValue(c, out folded)) c = folded;
            }
            if (char.IsLetterOrDigit(c))
            {
                sb.Append(c);
                lastSpace = false;
            }
            else if (c == '\'' || c == '’')
            {
                // don't -> dont，避免拆成两个词
                continue;
            }
            else
            {
                if (!lastSpace)
                {
                    sb.Append(' ');
                    lastSpace = true;
                }
            }
        }
        return sb.ToString().Trim();
    }

    internal static string Compact(string norm)
    {
        if (string.IsNullOrEmpty(norm)) return "";
        var sb = new StringBuilder(norm.Length);
        for (var i = 0; i < norm.Length; i++)
        {
            var c = norm[i];
            if (char.IsLetterOrDigit(c)) sb.Append(c);
        }
        return sb.ToString();
    }

    private static string[] SplitTokens(string norm)
    {
        if (string.IsNullOrWhiteSpace(norm)) return new string[0];
        return norm.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
    }

    private static string JoinTokens(string[] tokens, int start, int endExclusive)
    {
        if (endExclusive - start == 1) return tokens[start];
        var sb = new StringBuilder();
        for (var i = start; i < endExclusive; i++)
        {
            if (i > start) sb.Append(' ');
            sb.Append(tokens[i]);
        }
        return sb.ToString();
    }

    private static string ToHalfWidth(string text)
    {
        if (string.IsNullOrEmpty(text)) return "";
        var sb = new StringBuilder(text.Length);
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c == '\u3000') sb.Append(' ');
            else if (c >= 0xFF01 && c <= 0xFF5E) sb.Append((char)(c - 0xFEE0));
            else sb.Append(c);
        }
        return sb.ToString();
    }

    private static bool HasNonAscii(string s)
    {
        for (var i = 0; i < s.Length; i++)
        {
            if (s[i] > 127) return true;
        }
        return false;
    }

    private static bool ContainsAnyMarker(string lowerText, string[] markers)
    {
        if (string.IsNullOrEmpty(lowerText)) return false;
        for (var i = 0; i < markers.Length; i++)
        {
            var m = markers[i];
            var idx = lowerText.IndexOf(m, StringComparison.Ordinal);
            while (idx >= 0)
            {
                // 纯 ASCII 短词（如 dj / live / ktv / cover）要求词边界，避免误伤包含 dj/live 的正常英文单词（如 alive / olive / discover）
                if (!IsAsciiWord(m) || HasAsciiWordBoundary(lowerText, idx, m.Length))
                    return true;
                idx = lowerText.IndexOf(m, idx + m.Length, StringComparison.Ordinal);
            }
        }
        return false;
    }

    private static bool IsVariantWord(string compactTok)
    {
        // 使用去空格紧凑后的版本词表匹配（使 spedup / offvocal 等紧凑形式也能识别）
        return ContainsAnyMarker(compactTok, VariantMarkersCompact);
    }

    private static bool IsPureVariantLabel(string normText)
    {
        return PureVariantLabels.Contains(Compact(normText));
    }

    private static bool IsAsciiWord(string s)
    {
        for (var i = 0; i < s.Length; i++)
        {
            var c = s[i];
            if (!((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == ' ' || c == '.')) return false;
        }
        return true;
    }

    private static bool HasAsciiWordBoundary(string text, int start, int length)
    {
        var beforeOk = start == 0 || !IsAsciiLetter(text[start - 1]);
        var afterIdx = start + length;
        var afterOk = afterIdx >= text.Length || !IsAsciiLetter(text[afterIdx]);
        return beforeOk && afterOk;
    }

    private static bool IsAsciiLetter(char c)
    {
        return (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z');
    }
}
