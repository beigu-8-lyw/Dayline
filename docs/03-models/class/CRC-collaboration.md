# 共享协作管理子系统 CRC 卡

UC31–UC39 · [图源](class-05-collaboration.puml) · [PNG](class-05-collaboration.png)

## 实体与协作职责

### CRC-P07：SharedProject（共享项目）

| 类名（Class） | SharedProject |
|---|---|
| **职责（Responsibilities）** | **协作者（Collaborators）** |
| - 维护独立于个人项目的共享项目标识与非空标题（BR04），为成员提供共享日程协作入口（UC31） | `User` |
| - 创建时与创建者的发起者成员关系一并持久化保存（BR08） | `ProjectMembership` |
| - 校验操作者当前有效成员资格，提供成员邀请入口与有效成员名单查询（BR03、BR08、BR10） | `Invitation`、`SharedSchedule` |

---

### CRC-P08：ProjectMembership（共享项目成员关系）

| 类名（Class） | ProjectMembership |
|---|---|
| **职责（Responsibilities）** | **协作者（Collaborators）** |
| - 按项目维度记录账号在指定共享项目中的成员身份（`INITIATOR` 或 `PARTICIPANT`）与加入时间（UC31、UC33） | `SharedProject`、`User` |
| - 保证发起者与参与者具有一致的成员操作权限：均可邀请成员、发布全体或定向日程并维护自身有权限的日程（BR08、AT-NFR01-02） | `ProjectMemberRole` |

---

### CRC-P09：Invitation（共享项目邀请）

| 类名（Class） | Invitation |
|---|---|
| **职责（Responsibilities）** | **协作者（Collaborators）** |
| - 独立承载项目有效成员向指定账号发出的待加入请求，维护邀请状态（`PENDING` / `ACCEPTED` / `DECLINED` / `REVOKED` / `EXPIRED`）与有效期（UC32） | `SharedProject`、`User` |
| - 发起前校验目标账号是否已是项目有效成员或已存在待接受邀请并提示当前状态（BR09） | `ProjectMembership` |
| - 仅允许对应受邀账号执行接受操作，接受前不赋予查看项目日程的权限；接受成功后创建参与者成员关系，重复接受已成功邀请时复用既有成员关系（BR09、UC33） | `InvitationStatus` |

---

### CRC-S02：SharedSchedule（共享项目日程）

| 类名（Class） | SharedSchedule |
|---|---|
| **职责（Responsibilities）** | **协作者（Collaborators）** |
| - 维护所属共享项目（BR01）、发布者账号、非空标题（BR04）、起止时间（`endTime > startTime`，BR07）、发布范围（`ALL_MEMBERS` / `TARGETED_MEMBERS`）与生命周期状态（`PUBLISHED` / `COMPLETED` / `CANCELLED`） | `SharedProject`、`User` |
| - 在列表、详情及所有维护操作中一致校验操作者当前有效项目成员资格与发布范围：`ALL_MEMBERS` 对项目全体有效成员开放，`TARGETED_MEMBERS` 仅对有效发布者及有效接收人开放（BR03、BR10、AT-NFR01-02/03） | `ScheduleRecipient` |
| - 修改已发布日程时作用于原记录，保留原标识、所属共享项目与发布范围不变（BR07、BR10、UC36） | `ScheduleScope`、`SharedScheduleStatus` |
| - 确认取消后将状态置为 `CANCELLED` 并退出有效日程列表，拒绝后续完成请求；对未取消日程支持标记完成并保持幂等，权限范围内成员读取同一状态（BR07、BR11、UC37–UC38、AT-NFR02-04） | |

---

### CRC-S03：ScheduleRecipient（定向日程接收人）

| 类名（Class） | ScheduleRecipient |
|---|---|
| **职责（Responsibilities）** | **协作者（Collaborators）** |
| - 记录定向共享项目日程（`scope = TARGETED_MEMBERS`）的指定接收成员清单与加入时间（UC39） | `SharedSchedule`、`User` |
| - 强制校验所有接收人均为所属共享项目的有效成员，名单非空且按用户去重（BR03） | `SharedProject` |
| - 协同 `SharedSchedule.canAccess(user)` 阻断未入选项目成员（包括非发布者且未入选的项目发起者）的读取与维护请求（AT-NFR01-03） | |

## 业务规则追溯

| 规则 | 职责 |
|---|---|
| **BR04**（标题非空） | `Area`、`PersonalProject`、`ProjectHeading`、`SharedProject` 创建及编辑前去除首尾空白校验非空 |
| **BR08**（共享项目创建与同等权限） | `User.createSharedProject()` 原子创建 `SharedProject` 与 `INITIATOR` 角色的 `ProjectMembership`；`INITIATOR` 与 `PARTICIPANT` 权限一致（AT-NFR01-02） |
| **BR09**（受邀账号校验与幂等接受） | `Invitation` 独立于 `ProjectMembership` 建模，接受前受邀人不在有效成员集合内；重复调用 `accept()` 幂等复用既有 `ProjectMembership` |
| **BR01 / BR02**（归属边界清晰） | `PersonalSchedule` 强归属 `User`；`SharedSchedule` 强归属 `SharedProject`，两者实体独立，权限模型互不混淆 |
| **BR03 / BR10**（成员资格与发布范围一致校验） | `SharedSchedule.canAccess(user)` 先校验 `SharedProject.isActiveMember(user)`，再按 `ScheduleScope` 与 `ScheduleRecipient` 判定访问权（AT-NFR01-02/03） |
| **BR07**（时间合法、手动完成与取消约束） | `validateTimeRange()` 强制 `endTime > startTime`；个人日程与共享日程均手动完成且幂等；`SharedSchedule.status == CANCELLED` 时拒绝 `markCompleted()` |
| **BR11**（删除/取消确认） | 个人日程删除与共享日程取消均需先明确目标并取得用户确认 |
| **AT-NFR02-04**（完成状态跨视图一致） | 个人日程与定向共享日程的 `markCompleted()` 直接更新原记录，列表与详情读取同一状态且定向范围保持不变 |
