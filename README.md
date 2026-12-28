# DebuffBand-CN

国服适配版 DebuffBand —— FF14 卫月(Dalamud)插件。

> **上游项目 / Upstream**: [xozpLe4f/DebuffBand](https://github.com/xozpLe4f/DebuffBand)（AGPL-3.0）
> 本仓库不是官方版本，是基于上游 v1.2.0 的独立修改版，依照 AGPL-3.0 以相同许可发布。
> This is an unofficial fork-independent adaptation of [xozpLe4f/DebuffBand](https://github.com/xozpLe4f/DebuffBand), licensed under AGPL-3.0.

## 与上游的差异 / Changes from upstream

1. **简体中文界面** —— 设置界面与聊天消息新增简体中文，可在设置左下角 language 切换 日本語 / English / 中文
2. **正面效果显示**（v1.3.0 新增）—— 可同时显示自身增益状态，排在弱化效果下方（默认开启，可在"显示内容"页关闭）
3. **国服环境适配** —— 针对 Dalamud 15.0.4.3（国服 XIVLauncherCN）编译；设置界面字库扩充了简体中文字形
4. debuff 的名称与效果文字始终跟随游戏语言（国服客户端显示简体中文），与上游行为一致

## 与上游的兼容性说明

- 插件内部名仍为 `DebuffBand`，版本号在上游基础上顺延（1.3.x）
- 仅修改显示逻辑与文案，不改变上游的读取方式（只读游戏状态，不写入任何游戏数据）
- 上游未来更新到更高版本时，本仓库会跟进合并并保持上述改动

## 安装（国服 XIVLauncherCN）

在卫月"自定义插件仓库"中添加以下地址（国内直连可用）：

```
https://gh-proxy.com/https://raw.githubusercontent.com/FeiChaiWang/DebuffBand-CN/main/repo.json
```

然后游戏内 `/xlplugins` 搜索 DebuffBand 安装即可。

- 需要 Dalamud **15.0.4.3 或以上**（游戏内 `/xldev` 查看）
- 若 gh-proxy 不可用，也可把上面的 URL 换成其他 GitHub 镜像前缀

## 许可 / License

AGPL-3.0（与上游一致）。详见 [LICENSE](LICENSE)。
上游作者：xozpLe4f。感谢原作者的优秀插件。

---

*使用第三方插件存在违反游戏用户协议的风险，请自行斟酌。*
