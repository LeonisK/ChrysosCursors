using System;
using System.Linq;

internal static class SetInfo {
    public static readonly string[] Id = "Cyrene Phainon Castorice Aglaea Tribbie Mydei Anaxa Cipher Hyacine Hysilens Cerydra Evernight DanHeng Together".Split();
    public static readonly string[] Name = "昔涟 白厄 遐蝶 阿格莱雅 缇宝 万敌 那刻夏 赛飞儿 风堇 海瑟音 刻律德菈 长夜月 丹恒·腾荒 逐火同行".Split();
    public static readonly string[] Role = "Arrow Help AppStarting Wait Crosshair IBeam NWPen No SizeAll SizeWE SizeNESW Hand SizeNS SizeNWSE UpArrow Pin".Split();
    public static readonly string[] Label = "常规选择 帮助选择 后台运行 忙碌等待 精确选择 文本输入 手写笔 不可用 移动 水平缩放 斜向缩放↗ 链接选择 垂直缩放 斜向缩放↘ 备用选择 位置选择".Split();
    public static readonly int[] Sizes = {256,128,96,64,48,32};
    public static readonly int[] Options = {32,48,64};
    public static readonly string[] ScaleNames = {"小","中","大"};
    public static readonly string[] Accent = "FFA2CD 8FC2FF DBA6FE F3C463 FF7469 FF9D62 78E8CB A49CF8 FF9B9C 9CA3FE 70E3FF E37A9B 66D6DE EAC77B".Split();
    public static int Team { get {return Id.Length-1;} }
    // One artist per Windows role. All thirteen appear in the mixed scheme.
    public static readonly int[] Lineup = {0,8,4,2,12,6,9,10,7,3,1,0,5,11,12,4};
    public static int Owner(int k,int i){return k==Team ? Lineup[i] : k;}
    public static string Caption(int k,int i){return Pose[Owner(k,i)][i];}
    public static string FileName(int k,int i){return Id[k]+"/"+Role[i]+".cur";}
    public static readonly string[][] Pose = {
        "花开有约 花语入梦 流光沙漏 绕指心事 定格此刻 翻开往昔 如我所书 暂不剧透 带上迷迷 系个心结 纸翼寄信 比心给你 花开成伞 书里有你 挽弓逐星 枕书入梦".Split(),
        "扛剑问好 是在叫我 忙收麦子 麦田放空 剑锋所向 读反了吗 画个太阳 烤过头了 背包出发 面包分你 破晓一剑 来击个掌 掌心朝阳 滑铲出击 以心起誓 麦穗送别".Split(),
        "蝶栖掌心 躲在结后 花儿别谢 蝶落鼻尖 闻香识花 蝶翼图鉴 描绘蝶影 不敢碰呀 骑龙出游 蝶翼舒展 追蝶而去 轻轻一点 举高小龙 俯身拾花 月镰在手 花间小憩".Split(),
        "牵起金线 选哪块布 缝一针吧 午后花茶 金线穿针 新衣初成 勾勒衣裙 作茧自缚 抱缎赶路 量体裁衣 金剪裁云 金线织心 衣架高挂 熨平褶皱 人偶待命 裹毯安睡".Split(),
        "开门见喜 谁的来信 邮差快跑 等待点火 望远寻路 大声读信 盖上火漆 守口如瓶 抱紧火箭 挥旗引路 火箭升空 飞信送达 举起包裹 投进信箱 大声传讯 箱中向导".Split(),
        "狮爪出击 石榴分你 再举一组 剥颗石榴 蓄势如狮 菜单全要 石上刻狮 怒火上头 扛石赶路 拉到极限 黄金勾拳 放马过来 狮崽举高 拳撼大地 王座小坐 满口石榴".Split(),
        "掌中萌芽 此话当真 调配试剂 书盖午休 晶石检视 批阅论文 黑板时间 容我静静 书山跋涉 展开星图 疑问生枝 请看此页 举瓶观察 镜下求真 恐龙抗议 悉心栽培".Split(),
        "金币到手 两手空空 数到眼花 守财装睡 宝箱窥探 这笔谁还 猫爪签名 钱包空了 携款潜行 金链拉直 飞扑宝石 招财猫爪 加冕时刻 悄悄顺走 捂嘴偷乐 宝藏在此".Split(),
        "抱紧伊卡 量量体温 调制药膏 甜蜜负担 听听心跳 填写病历 画颗爱心 先贴一下 出诊路上 绷带展开 乘风而起 给你颗糖 花伞撑开 贴心包扎 治愈之心 风信子香".Split(),
        "请听潮声 贝中回响 拨动琴弦 浪上轻哼 对光看珠 看谱哼唱 谱写旋律 捂住耳朵 乘鲸破浪 横笛一曲 乐队准备 海螺赠你 水中世界 轻触涟漪 谢幕致意 归于蚌中".Split(),
        "执后开局 再说一遍 计时开始 静候落子 审视棋局 宣读诏书 玉印落定 一票否决 推车前进 布局天下 权杖所向 这步将军 扶正王冠 王棋倾倒 按剑待命 骑士领航".Split(),
        "指尖残月 对镜探问 水母入梦 月上独坐 指间窥视 相册旧影 照片背面 保持安静 撑伞夜游 绯带轻展 放飞幽灵 黑花相赠 仰望红月 破镜拾忆 抱兔痛哭 藏在花间".Split(),
        "龙灵贴贴 听蝶振翅 准备快门 盘龙凝神 镜头对焦 查阅智库 墨落游龙 磐岩之盾 乘龙远行 横枪守阵 金龙出枪 轻点龙鼻 托举山岳 一枪镇地 守护同袍 掌中山河".Split()
    };
}
