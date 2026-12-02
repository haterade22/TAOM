"""Build the Simplified Chinese edition of the December 2026 newsletter, for Afdian.

The text follows ../_src/gen_newsletter.py (the English edition, after its fact check). Names follow
the Chinese team's text in the game (tools/translation_reference/cns.json; review #1421).
Images come from ./images (the Chinese graphics). Prose rule: no em or en dash.
"""
import html
import re
import shutil
from pathlib import Path

ROOT = Path(__file__).resolve().parent
IMG = ROOT / "images"
UP = ROOT / "upload"

TITLE = "魔戒人类纪元开发通讯 2026年12月：大路长长，延绵不绝"

B = []
img_no = [0]


def h2(t): B.append(("h2", t))
def h3(t): B.append(("h3", t))
def p(t): B.append(("p", t))
def ul(*items): B.append(("ul", list(items)))
def short(*items): B.append(("short", list(items)))
def quote(t): B.append(("quote", t))
def note(t): B.append(("note", t))


def img(stem, alt):
    img_no[0] += 1
    B.append(("img", (img_no[0], stem, alt)))


# ---------------------------------------------------------------- opening
p("自由人民的朋友们，暗影势力的仆从们：")
p("好久不见。我们上一次发布开发通讯还是在10月，从那以后团队一刻也没有停下。本期涵盖我们在 <b>v2.0.42 和 v2.0.43</b> "
  "中完成的全部内容：现在就能玩到的新内容，将在<b>12月开发测试版</b>中率先交给赞助者的新内容，以及对全新战斗系统的深入解析。"
  "本期内容很长，这是有意为之。请收藏本文，需要查数值时随时回来翻阅。")
p("每个章节都有标注。<b>现已推出</b>：已包含在 v2.0.43 中。<b>赞助者测试版</b>：将随12月11日左右的开发测试版推出。")

short("<b>现已推出：</b>在“漫长的败仗”中坚守<b>米那斯提力斯</b>，可选普通或困难难度",
      "<b>现已推出：</b>两场原著剧情战役：<b>远征队的分裂</b>，以及从艾森加德一方进攻海尔姆深谷",
      "<b>现已推出：</b>孤山的第一批<b>战车</b>，由披甲战羊牵引",
      "<b>赞助者测试版：</b>每个兵种都有了<b>兵种定位</b>，24个王国拥有各自的<b>特长兵种</b>，每个种族都有自己的作战方式",
      "<b>赞助者测试版：</b><b>食人妖第一版</b>、九种战车兵种，以及用鼠标指挥整场战斗",
      "<b>赞助者测试版：</b><b>黑森林盔甲重制</b>")

# ---------------------------------------------------------------- dev build
h2("12月开发测试版")
img("devbuild", "12月开发测试版")
p("<b>12月11日左右</b>，赞助者将拿到一个开发测试版。它包含本期标注为<b>赞助者测试版</b>的全部内容，以及<b>黑森林盔甲的重制</b>。")
p("开发测试版就是字面意思：仍在开发中的版本。下面的部分新内容已在我们自己的测试战斗中跑过，但其中大部分内容，你们将是第一批玩到的人。"
  "数值会调整，有些地方会感觉不对劲，而你们的反馈决定我们先修什么。安装说明会随测试版一起发布。")

# ---------------------------------------------------------------- troop roles
h2("深入解析一：每名士兵各司其职")
note("赞助者测试版。适用于野战和攻城战，默认开启。训练场和比武大会中不生效。可在模组选项中关闭。")
p("在此之前，《骑马与砍杀2》只认识四种士兵：步兵、弓箭手、骑兵和骑射手。刚铎长矛兵和乌鲁克狂战士在游戏眼里是一回事。"
  "现在不一样了。<b>超过1,100个兵种现在都有了自己的兵种定位</b>，定位决定了这名士兵擅长什么。")
h3("兵种定位从何而来")
ul("大多数定位来自兵种携带的装备。主手持矛即为长矛兵（Spearmen）。双手武器，或没有盾牌的单手武器，即为冲击步兵（Shock Infantry）。骑在马上用弓即为骑射手（Horse Archers）。",
   "少数精英定位由我们手工指定，因为单凭装备看不出来：长枪兵（Pikemen）、持盾兵（Shieldbearers）、卫兵（Guards）、狂战士（Berserkers）、长弓手（Longbowmen）、具装骑兵（Cataphracts）、斥骑（Outriders）等等。",
   "每个兵种还有一个<b>负重等级</b>：轻型、中型或重型，以同阶兵种的常规护甲为基准衡量。食人妖和巨兽属于超重型或巨型。",
   "定位属于兵种本身。士兵升级后，会采用新兵种的定位。",
   "你可以在每个兵种的百科全书页面查看其定位，鼠标悬停可看到全部加成。在兵种树中，每张卡片上都标有简短代码（SP、G、HA 等）。"
   "游戏内的定位名称目前大多显示为英文。")
img("roles_1", "兵种定位（上）：步兵、弓箭手与弩手")
img("roles_2", "兵种定位（下）：骑兵、巨兽、将领与负重等级")
h3("三个值得一试的打法")
ul("<b>以矛制骑。</b>原地站定、架好长矛的长矛兵，攻击冲锋而来的骑兵时伤害提高40%，并可能使战马人立而起。在敌骑冲到之前，让你的长矛阵停下。",
   "<b>冲击部队要跑起来。</b>冲击步兵和狂战士在奔跑中撞入敌阵时打击最重。从远处下达冲锋命令，不要原地起步。",
   "<b>卫兵稳住阵线。</b>卫兵能稳定8米内所有友军的士气。把他们放在你的阵线最容易弯折的地方。")
p("<b>破盾。</b>玩家一直希望有能克制盾墙的兵种。现在，冲击步兵和狂战士对格挡自己的盾牌造成的伤害提高40%。"
  "以此为特长的王国还会将其提升到46%、52%或60%。我们的决斗计算器显示，一面普通盾牌现在大约挨五下就会碎，而以前是七下。"
  "艾森加德的狂战士和乌姆巴尔的冲击部队破盾最快。目前计算器是我们唯一的衡量手段：请告诉我们实战中的感受。")

# ---------------------------------------------------------------- kingdoms
h2("深入解析二：各王国及其特长兵种")
note("赞助者测试版。")
p("中洲各王国现在都以自己的士兵闻名。艾森加德的长枪兵与狂战士。河谷邦的长弓手。洛汗的枪骑兵。鲁恩的具装骑兵与战车。黑蛮地的轻装山民。"
  "我们为24个王国逐个兵种手工设定了特长。可汗德使用鲁恩的兵种，阿巴尼萨使用哈拉德的兵种。"
  "鲁道尔、南罗瓦尼安、迷雾山脉奥克和蓝岩半兽人暂时还没有特长。")
h3("特长如何运作")
ul("特长分为三个等级：<b>优秀</b>（绿色）、<b>稀有</b>（紫色）和<b>传奇</b>（橙色）。",
   "等级会让该王国对应定位兵种的加成分别乘以 <b>1.15、1.3 或 1.5</b>。冲击步兵冲锋伤害提高25%，而艾森加德的传奇狂战士冲锋更猛。",
   "耐力加成随等级增长，惩罚则永远不会增长。",
   "你可以在王国页面上看到该王国的特长，也可以在开始新战役前的王国选择界面上看到。",
   "兵种卡片上的定位代码会显示为对应等级的颜色，让你一眼看懂整棵兵种树。",
   "强盗势力（黑蛮地劫掠者、鲁恩劫掠者、海盗等）沿用其母国的特长与加成。")
p("<b>刺客标记。</b>84个特定兵种带有额外的标记，在兵种页面上显示为橙色：魔多神殿的黑努门诺尔人、伊希利恩游侠等。"
  "他们造成的伤害提高15%，穿透15%的护甲，其中的射手装填更快。在兵种树中，他们的代码显示为所属王国对应等级的颜色。"
  "刚铎、哈拉德、魔多和多古尔都拥有传奇级的刺客标记。")
img("kingdoms_1", "王国特长：精灵、矮人与西方人类")
img("kingdoms_2", "王国特长：东方、南方与暗影势力")

# ---------------------------------------------------------------- peoples
h2("深入解析三：每个种族都有自己的作战方式")
note("赞助者测试版。适用于野战和攻城战。")
p("定位说明士兵做什么，种族决定他怎么做。现在，每个种族面对伤亡、兵力对比、主将阵亡和脚下的地形，都有各自的反应。")
ul("<b>奥克与半兽人</b>（艾森加德和多古尔都的乌鲁克除外）在阳光下战斗力下降，在夜间更强。他们的箭矢带毒。"
   "他们不太在乎同伴的死亡，占上风时士气高涨，主将阵亡时则军心涣散。所以，先杀首领。",
   "<b>精灵</b>对每一次阵亡都格外敏感，在林间作战最强。精灵之手射出的精灵箭矢，以及任何人手中的精灵名剑，对奥克伤害更高。",
   "<b>矮人</b>生性顽强。在山地和雪地中受到的伤害更低，兵力处于劣势时盾阵也不会崩溃。",
   "<b>洛汗骑兵</b>在开阔地上最强。洛汗主将阵亡时，每一名骠骑都会陷入狂怒，30秒内伤害提高。",
   "<b>刚铎</b>在攻城战和盾墙中受到的伤害更低。<b>河谷邦</b>的弓手在平原和雪地上射得更狠。",
   "<b>贡达巴德</b>在雪地和山地中战斗力最强。它的掌旗手与洛汗一样，战斗持续越久，冲锋越猛。")
img("peoples", "每个种族都有自己的作战方式")
quote("试试这个：下次有食人妖朝你的阵线走来，派长矛兵上，而不是剑兵。食人妖受到长矛刺击的伤害会多出一半。")

# ---------------------------------------------------------------- tactics
h2("深入解析四：敌人也会动脑子")
note("赞助者测试版。方阵、掩护和环阵只用于野战，不用于攻城战。")
p("兵种定位不只为你服务，游戏中的AI将领同样会运用它们。")
ul("<b>方阵。</b>当敌方骑兵冲向一支长矛兵足够多的部队时，这支部队会停下并结成方阵，长矛向外。方阵中的长矛兵受到的穿刺伤害更低。",
   "<b>掩护。</b>骑兵会冲向最近的部队，所以后方的长矛兵以前根本迎不上骑兵的冲锋。现在，AI的长矛部队会移动到敌方骑兵与己方弓手之间的路线上。",
   "<b>环阵。</b>人数足够时，长矛兵会在己方弓手周围合拢成环，弓手站在环内。"
   "在我们最近八场对阵61名洛汗骑兵的测试战斗中，环阵每次都成功结成，240名弓手中有235人存活。",
   "<b>用对武器。</b>同时携带长矛和剑的士兵，现在会在骑兵冲锋时换上长矛，在城墙上更倾向于用剑，其他时候则使用自己更擅长的武器。"
   "这对你自己的士兵同样适用。",
   "当你统领大军时，你自己的士兵也会按定位编队：兽骑和战车编在一起，与骑兵分开。")
img("tactics", "战场上的AI将领：方阵、掩护与环阵")
p("来自我们测试的一个警告：在一场战斗中，61名骑兵冲击40名AI长矛兵和30名弓手，AI一方无一阵亡。"
  "长矛阵列合在一起可能过强了。请告诉我们你们的实际体验。")

# ---------------------------------------------------------------- trolls
h2("深入解析五：食人妖，第一版")
note("赞助者测试版。")
p("丘陵食人妖终于拥有了一整套专属动画，以及像食人妖一样作战的代码。这是第一版，第二版将进一步打磨动画并加入更多细节。")
ul("<b>食人妖重击。</b>一次挥击最多命中弧线内的五个人，造成50至70点伤害。无法格挡，并会把骑手打下马。"
   "盾牌能挡下一半伤害并让持盾者站稳脚跟，但每次重击都会消耗盾牌30%的耐久，第四击就会把盾打碎。",
   "<b>践踏。</b>食人妖的踢击现在改为践踏，会击倒3米范围内的所有人，且无法被打断。",
   "<b>地面猛击。</b>分为上砸、左砸和右砸三种。上砸最多可击倒十人，侧砸最多六人。",
   "<b>咆哮。</b>12米内的所有敌人士气下降。每分钟一次。",
   "游戏中的AI食人妖会自行使用猛击和咆哮。玩家操控的食人妖用 V 键加方向施放，这套按键之后还会调整。",
   "新兵种：<b>贡达巴德山地食人妖</b>。")
img("trolls", "食人妖第一版：招式一览")

# ---------------------------------------------------------------- chariots
h2("战车出征")
note("孤山第一批战车：现已推出。九种战车兵种：赞助者测试版。")
p("在 v2.0.43 中，孤山的第一批战车已经登场：两头披甲战羊拉着一辆矮人战车，车上的矮人手持长矛、盾牌和斧头作战。")
p("在赞助者测试版中，<b>每种战车都是独立的兵种</b>：鲁恩六种，孤山三种。")
ul("<b>鲁恩</b>获得完整的五级战车线：从战车民步卒起步，由劫掠战车一路升到督军战车。鲁恩战车的速度为75，而中洲最快的马只有68。",
   "<b>可哈穆尔的黑战车</b>独立于升级线之外，披挂可哈穆尔本人的盔甲。你可以从鲁恩使者处购买，或作为鲁恩的封臣获得。",
   "<b>孤山</b>的破阵战羊手现在可以升级为战羊战车，再到战争战车，最后是钢铁战车，即领主座驾。"
   "战羊战车的机动性低于鲁恩战车（20对25）：机器更重，更难操控。",
   "战车会冲撞前方的一切，鲁恩和孤山在这方面都是传奇级。但拉车的牲畜受到的箭矢伤害是三倍。弓手们，瞄准拉车的牲口。")
img("gal_chariots", "战车：战场实况，以及从概念图到模型")
img("chariot_lines", "九种战车，两条升级线")
p("战车工坊的下一步：更多矮人战羊战车，然后是<b>贡达巴德的奥克座狼战车</b>。")

# ---------------------------------------------------------------- seat
h2("居高临下，统御全局")
note("赞助者测试版。仅限单人模式战斗。")
p("战斗中按 <b>Q</b>，观望之椅会把你的视角从英雄身上抬升到指挥官视角。"
  "在赞助者测试版中，你可以在这里用鼠标指挥整场战斗，就像玩策略游戏一样。")
ul("单击一支部队即可选中，拖动框选可选中多支。右键单击可移动，或冲锋光标下的敌人。",
   "底部的<b>部队卡片</b>显示每支部队的人数、战力、士气和箭矢。",
   "<b>行军路线（Paths of the Host）：</b>地面上的绿色箭头表示部队的行进路线，红色箭头表示冲锋路线。按住空格键可查看所有路线。",
   "<b>射程弧线</b>显示所选弓手的射程。光标下的敌人会亮起橙红色轮廓，让你知道右键会攻击谁。",
   "两种新指令：<b>奔袭（Ride to Ruin）</b>，行军并冲锋任何靠近路线的敌人；<b>警戒（Keep Watch）</b>，坚守一点，冲锋任何进入40米范围的敌人。",
   "<b>保持阵形（Keep the Shape）：</b>圆阵、方阵或纵队在移动时保持原有阵形。",
   "时间按钮：放慢战斗、暂停，或最高加速到十倍。")
img("seat", "观望之椅：操作一览")
h3("更大规模的战斗，看你的电脑扛不扛得住")
ul("<b>大型战斗（Large Battles）</b>（可选，默认关闭，在模组选项中开启）：野战或自定义战斗中的步兵数量约为原来的两倍。",
   "<b>减轻军势（Lighten the Host）</b>（可选，默认关闭，在模组选项中开启）：当野战规模超过你设定的人数（默认1,500）时，"
   "五项画面设置会在这场战斗中自动降低，战斗结束后恢复。",
   "战斗界面现在换上了人类纪元的风格：石色、金色和米色，取代原版游戏的霓虹绿。")

# ---------------------------------------------------------------- campaign
h2("鲜活的中洲")
p("在战役地图上，新内容分属 v2.0.43 和赞助者测试版，图中标明了各自归属。")
ul("<b>势力强度（Realm power）</b>（赞助者测试版）：开始新战役时，可以让暗影势力或自由人民强50%，也可以自己设置每个势力，从一半到两倍。"
   "它会改变其领主部队和守军的规模、民兵和志愿兵、军饷，以及自动结算时的战斗力。你自己的家族永远不受影响。"
   "（v2.0.43 已推出：通过控制台命令调整部队和守军规模。）",
   "<b>以劫掠为生的大军</b>（赞助者测试版）：贡达巴德、迷雾山脉奥克、半兽人和蓝岩劫掠村庄时获得双倍战利品，其领主也会更频繁地劫掠。"
   "如果你扮演其中之一，你也一样。",
   "<b>战争需要时间</b>（赞助者测试版）：开启胜利条件时，魔戒大战现在至少持续两年。以前，全面战争开始后几分钟内战争就可能结束。",
   "<b>中洲事件</b>（赞助者测试版，仅单人模式）：游戏的101个随机地图事件中，有98个现在改写为中洲内容，贴合你的阵营和种族，另有一个被移除。"
   "精灵永远不会生病。卡拉迪亚从此退场。",
   "<b>故人相识</b>（赞助者测试版，仅单人模式）：通过角色切换扮演原著英雄，或带上原著同伴，故人会认出他们。"
   "瑟兰杜伊会唤莱戈拉斯为“我儿”，埃尔隆德会称阿拉贡为“埃斯泰尔”。",
   "<b>声音</b>（现已推出）：索隆、萨茹曼和九戒灵会用自己的话语与你对话，每个势力的统治者也都有自己的口吻。"
   "在赞助者测试版中，矮人、精灵和奥克的要人也加入其中。",
   "<b>流浪者</b>（赞助者测试版）：流浪者只出现在自己阵营的城镇。自由人民的酒馆里再也不会有奥克喝酒了。")
img("campaign", "鲜活的中洲")

# ---------------------------------------------------------------- out now
h2("现已推出：新的战斗")
note("v2.0.43 现已推出。需要《骑马与砍杀2》v1.5.7（Steam 测试分支）。v2.0.42 的存档仍可读取。")
ul("<b>漫长的败仗：米那斯提力斯。</b>第二座要塞。你扮演伊姆拉希尔亲王，坚守第一层城墙抵御魔多。每四波一次，戈巴格、戈斯魔格和巫王会亲自领军。"
   "可选普通或困难难度。困难难度的敌人多出四分之一，每种难度分别记录最佳成绩。",
   "<b>远征队的分裂。</b>战争纪事会在10天内提供帕斯加兰之战。自由人民玩家与远征队并肩作战，保住波洛米尔的性命。"
   "暗影阵营的玩家率领20名乌鲁克追杀他。<b>波洛米尔可以活下来。</b>",
   "<b>海尔姆深谷，双方皆可玩。</b>暗影阵营的玩家现在可以率领350名乌鲁克和艾森加德人类士兵攻打城墙。"
   "如果深谷陷落，洛汗在本局余下的时间里征召的志愿兵会减少。",
   "<b>训练场（Training Grounds）。</b>城镇竞技场改了新名字，新增可以押注自己的连战挑战，以及自由人民城镇中的团队演练。")
img("play", "现已推出：新的战斗")
h3("同样已推出（v2.0.42 与 v2.0.43）")
ul("<b>精灵语音：</b>男性精灵战斗和呐喊时有了自己的声音。莱戈拉斯加入守城时会说话。",
   "<b>战场装备掉落（Battle Gear Loot）</b>（可选，默认关闭，在模组选项中开启）：被击败的敌人可能掉落他们所穿戴的装备，"
   "但绝不会掉落重甲、精英或领主盔甲。",
   "<b>生育与衰老（Birth and Aging）</b>现在是新战役界面上的一个开关，不再需要单独的模块。",
   "<b>艾森加德</b>的部队和军团规模更大。更大的家族需要开始新战役才会生效。",
   "阵营界面现在以3D形式展示每个阵营的角色。",
   "巨型蜘蛛有了专属动画，座狼和恐狼的腿部动作节奏也恢复正常。",
   "商队护卫的费用降低约三分之一，你自己的商队移动更快。",
   "人类纪元的弹窗现在会暂停战役地图。",
   "<b>联机合作：</b>你的人类纪元生涯会保存在服务器上。")
h3("已修复（v2.0.42 与 v2.0.43）")
ul("“X 已被消灭”之后的崩溃。",
   "点击一场已半途结束的战斗时的崩溃。",
   "矮人进攻时战斗卡死。",
   "精英使者收取二十倍价格。",
   "晋升的同伴丢失你给他们的装备。",
   "以及大量名称、装备和文本方面的小修复。")

# ---------------------------------------------------------------- art workshop
h2("美术工坊")
p("以下内容都还没有进入游戏。这些工作将重建精灵与矮人的伟大城池。绘画是概念图：我们努力的目标。灰色图片是我们真实的模型，尚未加上石材与雕刻。")
h3("幽谷")
p("为最后家园打造的一整套城墙、厅堂和花园。建筑形态已获批准，交给我们的场景制作人员。"
  "雕刻部件（山墙、托架、叶形窗和肋穹顶凉亭）已完成雕塑。下一步：大山墙、大厅正面以及城墙缺口。")
img("gal_rivendell", "幽谷")
h3("洛丝罗瑞恩")
p("高居瑁珑树上的房屋和步道。第一座树屋已获批准，它的楼梯沿树干盘旋而上。现在，瑁珑树本身将得到应有的细节：真实的树皮、树根、苔藓和金色树冠。")
img("gal_lothlorien", "洛丝罗瑞恩")
h3("黑森林")
p("瑟兰杜伊的国度：树根与岩石筑成的城墙、山丘中的大门，以及深处的王座。攻城城墙的形态已获批准。现在每一段墙体都要逐一手工雕刻，直到看起来像出自大师之手。")
img("gal_mirkwood", "黑森林")
h3("孤山大门")
p("孤山的大门，为攻城战而建。坦白说：我们的第一版模型看起来不像矮人石匠大师的作品，所以我们正在逐张概念图地重建它。"
  "残破城墙的布局已获批准，新模型目前是白模。下面所有孤山大门的图片都是我们自己的模型，不是概念图。")
img("gal_erebor", "孤山大门")
img("gal_battle", "本月战斗：测试战斗截图")

# ---------------------------------------------------------------- closing
h2("公开开发")
img("philosophy", "公开开发")
p("本期的所有内容都还在开发中，我们会边做边打磨。我们尽早发布，与你们一起玩，修复你们发现的问题。")
p("这个团队只专注一件事：在《骑马与砍杀2》中打造极致的魔戒体验。我们的开发方式并不适合所有人，这没关系。"
  "如果你现在就想要一个完整、完美的全面改造模组，祝你好运。如果你喜欢这段旅程、喜欢这样的开发速度、喜欢看着这个模组在你眼前成长，谢谢你们。"
  "正是你们的支持让我们坚持下去。")
h3("致谢")
p("感谢 REDACTEDSTUFF 带来指挥视角、势力强度、中洲地图事件和一长串修复。感谢 KEYforcez 制作食人妖。"
  "感谢 TierOneTemplar 制作精灵语音和莱戈拉斯的台词。感谢 MinimalCash63 带来联机合作生涯和大量修复。感谢 Thyrell 的属性面板美术。"
  "感谢中文汉化团队 RuiNova 和 BLCC：本文的译名都采用他们在游戏中的译法。"
  "也感谢每一位提交错误报告的你：上面不少改动正是从你们的报告开始的。")
h3("轮到你了")
p("测试版发布后，请把遇到的每个错误发到我们 Discord（https://discord.com/invite/taom）的错误反馈频道，并说明出错时你在做什么。中洲见。")
p("赞助者测试版中，你最想先试哪一部分？在评论区告诉我们吧！")


# ---------------------------------------------------------------- render
def plain(t):
    return re.sub(r"<[^>]+>", "", t)


def md(t):
    return re.sub(r"</?b>", "**", t)


DASHES = re.compile("[–—]")


def text_of(val):
    return " ".join(val) if isinstance(val, list) else (val if isinstance(val, str) else "")


def build():
    for kind, val in B:
        assert not DASHES.search(text_of(val)), text_of(val)

    UP.mkdir(exist_ok=True)
    for old in UP.glob("*.png"):
        old.unlink()
    missing = []
    if (IMG / "header.png").exists():
        shutil.copy(IMG / "header.png", UP / "00_header_MAIN_MEDIA.png")
    else:
        missing.append("header")

    paste, prev, mdl = [], [], [f"# {TITLE}", ""]
    for kind, val in B:
        if kind == "h2":
            paste.append(f"<h2>{val}</h2>"); prev.append(f"<h2>{val}</h2>"); mdl += [f"## {plain(val)}", ""]
        elif kind == "h3":
            paste.append(f"<h3>{val}</h3>"); prev.append(f"<h3>{val}</h3>"); mdl += [f"### {plain(val)}", ""]
        elif kind == "p":
            paste.append(f"<p>{val}</p>"); prev.append(f"<p>{val}</p>"); mdl += [md(val), ""]
        elif kind == "note":
            paste.append(f"<p><i>{val}</i></p>"); prev.append(f'<p class="note"><i>{val}</i></p>'); mdl += [f"*{val}*", ""]
        elif kind == "quote":
            paste.append(f"<blockquote>{val}</blockquote>"); prev.append(f"<blockquote>{val}</blockquote>"); mdl += [f"> {val}", ""]
        elif kind in ("ul", "short"):
            items = "".join(f"<li>{i}</li>" for i in val)
            head = "<p><b>本期速览</b></p>" if kind == "short" else ""
            paste.append(head + f"<ul>{items}</ul>"); prev.append(head + f"<ul>{items}</ul>")
            mdl += (["**本期速览**"] if kind == "short" else []) + [f"- {md(i)}" for i in val] + [""]
        elif kind == "img":
            n, stem, alt = val
            name = f"{n:02d}_{stem}.png"
            if (IMG / f"{stem}.png").exists():
                shutil.copy(IMG / f"{stem}.png", UP / name)
            else:
                missing.append(stem)
            paste.append(f'<p class="marker">[IMAGE {n:02d}: {name}]</p>')
            prev.append(f'<figure><img src="upload/{name}" alt="{html.escape(alt)}"><figcaption>{n:02d} · {html.escape(alt)}</figcaption></figure>')
            mdl += [f"![{alt}](upload/{name})", ""]

    style = """body{background:#111;color:#eee;font:17px/1.7 'Microsoft YaHei','Noto Serif SC',serif;max-width:760px;margin:30px auto;padding:0 20px}
h1{font-size:30px}h2{font-size:24px;margin-top:38px}h3{font-size:19px}
.marker{background:#3a2a10;color:#f0d68f;border:1px dashed #d9b45f;padding:8px 12px;font-family:Consolas,monospace;font-size:15px}
figure{margin:18px 0}figure img{width:100%}figcaption{color:#aaa;font-size:14px}blockquote{border-left:3px solid #d9b45f;margin:12px 0;padding:4px 14px;color:#f0d68f}
.note{color:#bbb}"""
    (ROOT / "newsletter_zh_PASTE.html").write_text(
        f"<!doctype html><html><head><meta charset='utf-8'><title>{TITLE}</title><style>{style}</style></head><body>"
        f"<h1 id='t'>{TITLE}</h1><div id='body'>{''.join(paste)}</div></body></html>", encoding="utf-8")
    (ROOT / "newsletter_zh_PREVIEW.html").write_text(
        f"<!doctype html><html><head><meta charset='utf-8'><title>{TITLE} (preview)</title><style>{style}</style></head><body>"
        f"<figure><img src='upload/00_header_MAIN_MEDIA.png'></figure><h1>{TITLE}</h1>{''.join(prev)}</body></html>",
        encoding="utf-8")
    (ROOT / "newsletter_zh.md").write_text("\n".join(mdl), encoding="utf-8")

    # Afdian's article editor (Froala) offers H1 (标题) and H2 (副标题); each picture place is
    # {{IMG:NN}}, replaced in the browser by the uploaded picture's address.
    af = []
    for kind, val in B:
        if kind == "h2":
            af.append(f"<h1>{val}</h1>")
        elif kind == "h3":
            af.append(f"<h2>{val}</h2>")
        elif kind == "p":
            af.append(f"<p>{val}</p>")
        elif kind == "note":
            af.append(f"<p><i>{val}</i></p>")
        elif kind == "quote":
            af.append(f"<blockquote>{val}</blockquote>")
        elif kind in ("ul", "short"):
            head = "<p><b>本期速览</b></p>" if kind == "short" else ""
            af.append(head + "<ul>" + "".join(f"<li>{i}</li>" for i in val) + "</ul>")
        elif kind == "img":
            n, stem, alt = val
            af.append(f"<p>{{{{IMG:{n:02d}}}}}</p>")
    (ROOT / "afdian_body.html").write_text("".join(af), encoding="utf-8")

    # JPEG copies for upload: smaller than the PNGs, no chroma subsampling so the text stays sharp.
    try:
        from PIL import Image
        jp = ROOT / "upload_jpg"
        jp.mkdir(exist_ok=True)
        for old in jp.glob("*.jpg"):
            old.unlink()
        for f in sorted(UP.glob("*.png")):
            Image.open(f).convert("RGB").save(jp / (f.stem + ".jpg"), quality=92, subsampling=0)
    except ImportError:
        print("Pillow missing: no JPEG copies")
    # The Afdian cover: 2:1, at least 720 px high. Cut from the header card, 60 px below its top.
    try:
        from PIL import Image
        hdr = Image.open(IMG / "header.png").convert("RGB")
        hdr.crop((0, 60, hdr.width, 60 + hdr.width // 2)).save(ROOT / "cover_2x1.jpg", quality=92)
    except (ImportError, FileNotFoundError) as e:
        print(f"no cover: {e}")
    chars = sum(len(plain(text_of(v))) for k, v in B)
    print(f"blocks={len(B)} images={img_no[0]} chars={chars} missing={missing}")


if __name__ == "__main__":
    build()
