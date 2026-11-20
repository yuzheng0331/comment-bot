# T-110 多文件输入 + 条数上限说明

## 目标

一次拿到 N 条（比如 100）需要多次抓豆包再合并去重。现在 `gen.py --from-file` 只收一个文件。

## 改动

1. `--from-file` 可重复给出：`--from-file a.txt --from-file b.txt`；行合并后再去重。
2. 去重后不足 `--count` 时：如实打印「候选 X 条，去重后 Y 条，少于要求的 N 条」，**退出码 0**，不报错。
3. `--help` 里给三行示例：生成多少条（`--count`）、从哪来（`--from-file`/`--llm`/模板）、发送端用 `send.js --limit`。

## 验收

1. `python src/gen.py --from-file out/doubao-live.txt --from-file out/doubao.txt --count 60 --mix 3:5:2` → 打印合并后总数、去重丢弃数、保留数，退出码 0。
2. 同样的两个文件重复给四次（模拟 100 条场景）→ 仍退出码 0，打印「少于要求的 N 条」时的实际条数。
3. `python src/gen.py --count 5 --seed 1` 行为不变。
4. `python src/gen.py --help` 输出含三行示例。

## 禁止

- 不加依赖、不改去重算法、不碰 `docs/`、不动 `send.js`。

## 回执

`reports/T-110.md`：命令、实际条数、退出码。
