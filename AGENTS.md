# Agent instructions

## Agent skills

- 创建、认领、更新或关闭本地工单，以及记录决策工单时，先读 [.adev/agents/issue-tracker.md](.adev/agents/issue-tracker.md)。
- 构建、测试、启动、交付验收清单、处理手动验收结果，或生成任务辅助脚本与日志前，先读 [.adev/agents/verification.md](.adev/agents/verification.md)。
- 命名领域概念或记录架构决策前，先读 [.adev/agents/domain.md](.adev/agents/domain.md)。

## 历史资料与续办

[工作资料](.adev/)保存本仓库的历史记录。[工作索引](.adev/adr/0002-work-classification.md#工作索引)按主题链接工作目录和依据。邮件阅读插件另有[工单索引](.adev/feature/2026-10/email-reader/ticket-plan.md)。术语见[词汇表](.adev/GLOSSARY.md)，架构决策见 [ADR 目录](.adev/adr/)。

优先读取用户指定的文件。按名称或编号续办时，先查对应索引，再在工作资料中按编号或主题检索。该目录被 Git 忽略，搜索时显式包含它，例如 `rg --no-ignore -n '主题' .adev`。从来源文件所在目录解析相对链接，追到对应的规格、工单和验收证据。多个匹配会改变任务范围时，请用户区分。新文档按本次请求指定的位置保存。
