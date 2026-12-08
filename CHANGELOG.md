# Changelog

## 1.0.1

- 每个分类页严格限制为 12 × 4 = 48 组物品：页面格子占满后不再接收新的堆叠，并提示具体页面（如“春季作物”）已满。
- 修复“存入全部种子”在页面满时把多出的种子放进其他标签页的问题；多余的种子现在留在背包里，并提示哪些页面已满。
- 修复“整理”和打开/关闭箱子时的自动归类也不再跨标签页溢出；超过页面容量的物品会退回背包（背包满时掉在脚下），不会丢失。
- 修复提示文字里出现 `(no translation:section.separator)` 的问题：中文翻译里的空字符串被 SMAPI 当作缺失翻译。现在改用“、”分隔页面名（如“春季作物”、“夏季作物”），并加了兜底，翻译缺失时也不会再把代码字样显示到界面上。

## 1.0.0

- Added the Seed Box sold by Pierre for 50000 gold.
- Added 20 category pages: Spring / Summer / Fall / Winter / Multi-season × Crops / Fruit Trees / Bushes / Flowers.
- Each page has 12 × 4 = 48 slots.
- Added one-click deposit/withdraw, right-click single-item transfer, and stack merging.
- Added a Sort button that groups identical items together.
- Added bush support through Custom Bush Framework, including Cornucopia bushes.
- Added Chests Anywhere and Convenient Inventory compatibility.
- Only plantable seeds and saplings can be stored.
- Fixed Chests Anywhere's chest-switching UI disappearing after switching to a seed box: the seed box now keeps the chest/category dropdowns, so other chests can be opened directly from it.
- The Chests Anywhere hotkey now reopens the seed box like any other chest; the old workaround that always opened a different chest is no longer needed.
