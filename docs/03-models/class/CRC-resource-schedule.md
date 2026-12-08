# 资料与日程管理模块 CRC 卡

| 文档属性 | 内容 |
|---|---|
| 所属模块 | 工作区资料管理与固定日程管理模块 |
| 关联用例 | UC15–UC19（资料管理）、UC20–UC23（日程管理） |
| 关联规则 | BR01–BR04、BR07、BR11、BR12、NFR01、NFR02 |
| 关联类图 | [class-03-resource-schedule.puml](class-03-resource-schedule.puml) / [PNG](class-03-resource-schedule.png) |

---

## 1. CRC 卡清单

### CRC-R01：Resource（工作区资料）

| 类名（Class） | Resource（继承 `WorkspaceResource`） |
|---|---|
| **职责（Responsibilities）** | **协作者（Collaborators）** |
| - 维护工作区文档/文件的元数据（文件名、MIME 类型、大小、上传者、上传时间，UC15、UC17） | `Workspace` |
| - 关联底层文件内容引用，保证上传失败时不产生可下载的残缺资料记录（UC17、BR12） | `FileStorageRef` |
| - 支持所属分类设置与调整，修改分类不影响文件内容下载与工作区归属（UC18、BR01） | `ResourceCategory` |
| - 经权限校验后提供文件下载与确认删除能力（UC16、UC19、BR11、NFR01） | `User` |

---

### CRC-R02：ResourceCategory（资料分类）

| 类名（Class） | ResourceCategory |
|---|---|
| **职责（Responsibilities）** | **协作者（Collaborators）** |
| - 维护特定工作区内的资料分类名称与描述，用于对资料归类展示（UC15、UC18） | `Workspace` |
| - 校验分类名称有效性，删除或调整分类时不隐式破坏文件内容 | `Resource` |

---

### CRC-R03：FileStorageRef（文件存储引用）

| 类名（Class） | FileStorageRef |
|---|---|
| **职责（Responsibilities）** | **协作者（Collaborators）** |
| - 封装资料二进制文件的存储键、校验和（SHA-256）与大小，隔离元数据与文件内容存储 | `Resource` |
| - 校验文件类型与大小限制（UC17），支持一致性下载流提供与物理/逻辑清理（UC16、UC19） | |

---

### CRC-S01：ScheduleEvent（固定日程）

| 类名（Class） | ScheduleEvent（继承 `WorkspaceResource`） |
|---|---|
| **职责（Responsibilities）** | **协作者（Collaborators）** |
| - 维护固定事件的标题（非空，BR04）、开始时间、结束时间、可选说明与创建者（UC20–UC23） | `Workspace` |
| - 强制校验 `endTime > startTime`，且明确不提供任务“完成”状态（BR07） | `User` |
| - 维护乐观并发版本号 `version`，编辑提交时比对 `expectedVersion`；版本不一致时拒绝覆盖并返回冲突反馈，要求重新加载（UC22、NFR02） | `ConcurrencyConflict` |
| - 支持按日期区间判断是否与指定自然日相交，供今日看板与日期视图读取（BR13、UC29–UC30） | |

---

### CRC-S02：ConcurrencyConflict（并发冲突反馈 · 值对象）

| 类名（Class） | ConcurrencyConflict |
|---|---|
| **职责（Responsibilities）** | **协作者（Collaborators）** |
| - 封装共享日程并发修改冲突信息（提交版本号、最新版本号、冲突提示与需重新加载的最新状态，NFR02） | `ScheduleEvent` |
| - 向冲突方清晰反馈失败原因，防止静默覆盖先保存的修改（BR12、NFR02） | |

---

## 2. 关键业务规则与类职责映射

| 业务规则 / NFR | 落实类与设计要点 |
|---|---|
| **BR01**（资源强归属） | `Resource` 与 `ScheduleEvent` 均继承 `WorkspaceResource`，与 `Workspace` 为 `1 ●── 0..*` 组合关系 |
| **BR04**（标题非空） | `ScheduleEvent` 与 `Resource` 在创建/更新时校验名称或标题非空 |
| **BR07**（日程时间约束与不可完成） | `ScheduleEvent.validateTimeRange()` 校验 `endTime > startTime`；模型无 `isCompleted` 字段 |
| **BR11 / BR12**（删除确认与错误反馈） | 删除操作需确认；文件超限、权限失效或版本冲突时返回明确错误，不留下无效记录 |
| **NFR01**（权限隔离与下载控制） | `Resource.download()` 与写操作均经 `Workspace.hasPermission()` 实时鉴权 |
| **NFR02**（共享日程并发一致性） | `ScheduleEvent.version` 乐观锁 + `updateWithVersion(..., expectedVersion)` 返回 `ConcurrencyConflict` |
