# T-101 文本生成（gen.py + gen-doubao.js）

**状态：已由主控直接实现，本卡为追溯补记（违反分工，已加规则）。**

## 目标

产出可发布的评论文本，三个来源：豆包网页版自动抓取、粘贴导入、本地模板兜底；统一清洗 + 3-gram 去重 + 长度混杂，输出 `out/comments-*.jsonl`。

## 验收

1. `python src/gen.py --count 30 --seed 3` 同 seed 两次结果一致（实测 30/30）。
2. `python src/gen.py --from-file out/doubao.txt` 能读豆包输出（实测 7/7）。
3. `node --check src/gen-doubao.js` 通过；`--probe` 能列出豆包输入框与回复块选择器（**未跑**，需登录态）。
4. 去重阈值可调，超过阈值的句子被丢弃并计数（实测 90 生成 / 丢弃 46 / 保留 30）。

## 禁止

- 不加新依赖；不把评论文本写进仓库（`out/` 已 gitignore）。

## 回执

`reports/T-101.md`
