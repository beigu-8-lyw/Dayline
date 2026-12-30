using System.Net.Http;
using System.Windows;
using System.Windows.Controls;

namespace Dayline.Client;

public partial class MainWindow
{
    private record Team(Guid Id, string Title, string Role);
    private record Person(Guid UserId, string DisplayName, string Role);
    private record Invite(Guid Id, Guid ProjectId, string ProjectTitle, string InviterDisplayName);
    private const string Teams = "shared-projects";

    private async Task TeamPage()
    {
        var projects = await Items<Team>(Teams);
        var invitations = await Items<Invite>("me/invitations");
        Subtitle.Text = $"{projects.Length} 个项目    ·    {invitations.Length} 份待处理邀请";
        Line(ActionButton("＋ 创建共享项目", () =>
        {
            var title = new TextBox { MaxLength = 200 };
            var key = Guid.NewGuid().ToString();
            return Form("创建共享项目", async () =>
            {
                var created = await api.Send<Team>(HttpMethod.Post, Teams, new { title = title.Text }, requestKey: key);
                team = created.Id;
            }, ("项目名称", title));
        }, "PrimaryButton"));

        Section("成员邀请");
        if (invitations.Length == 0) Line(Text("没有待处理的邀请", InkTertiary));
        foreach (var invitation in invitations)
        {
            var path = $"invitations/{invitation.Id}";
            var row = new DockPanel();
            var decline = ActionButton("拒绝", async () =>
            {
                if (!Confirm($"拒绝加入「{invitation.ProjectTitle}」？")) return;
                await api.Send<object>(HttpMethod.Put, path + "/decline");
                await Render();
            }, "DangerButton");
            DockPanel.SetDock(decline, Dock.Right);
            row.Children.Add(decline);

            var accept = ActionButton("接受", async () =>
            {
                await api.Send<object>(HttpMethod.Put, path + "/acceptance");
                team = invitation.ProjectId;
                await Render();
            }, "PrimaryButton");
            accept.Margin = new Thickness(0, 0, 8, 0);
            DockPanel.SetDock(accept, Dock.Right);
            row.Children.Add(accept);

            row.Children.Add(Text($"{invitation.InviterDisplayName} 邀请你加入「{invitation.ProjectTitle}」", InkPrimary));
            Body.Children.Add(CardRow(row));
        }

        if (projects.Length == 0) return;
        var selected = projects.FirstOrDefault(p => p.Id == team) ?? projects[0];
        team = selected.Id;
        Section("我的共享项目");
        var tabs = new WrapPanel { Margin = new Thickness(0, 2, 0, 4) };
        foreach (var p in projects)
        {
            var active = team == p.Id;
            var button = ActionButton(p.Title, () => { team = p.Id; return Render(); }, "CapsuleFilterButton");
            button.Background = Ink(active ? AccentBlueSoft : SurfaceSidebar);
            button.Foreground = Ink(active ? AccentBlue : InkSecondary);
            if (active) button.FontWeight = FontWeights.SemiBold;
            button.Margin = new Thickness(0, 0, 8, 4);
            tabs.Children.Add(button);
        }
        Body.Children.Add(tabs);

        var route = $"{Teams}/{team}";
        var members = await Items<Person>(route + "/members");
        Section($"项目成员  ·  {members.Length}");
        foreach (var member in members)
        {
            var memberRow = new DockPanel();
            var isInitiator = member.Role == "INITIATOR";
            var badge = Pill(
                isInitiator ? "发起人" : "成员",
                isInitiator ? AccentPurple : InkSecondary,
                isInitiator ? AccentPurpleSoft : SurfaceSecondary);
            DockPanel.SetDock(badge, Dock.Right);
            memberRow.Children.Add(badge);
            memberRow.Children.Add(Text(member.DisplayName + (member.UserId == user ? "（我）" : ""), InkPrimary));
            Body.Children.Add(CardRow(memberRow));
        }
        var inviteBtn = ActionButton("＋ 邀请成员", () =>
        {
            var login = new TextBox { MaxLength = 32 };
            return Form("邀请成员", () => api.Send<object>(HttpMethod.Post, route + "/invitations",
                new { inviteeLoginName = login.Text.Trim() }), ("对方的登录名", login));
        }, "SecondaryButton");
        inviteBtn.Margin = new Thickness(0, 6, 0, 0);
        Line(inviteBtn);

        Section("共享日程");
        var schedules = await Items<SharedRow>(route + "/schedules");
        if (schedules.Length == 0) Line(Text("还没有发布的共享日程", InkTertiary));
        foreach (var row in schedules)
        {
            var completed = row.Status == "COMPLETED";
            var status = completed ? "已完成" : "已发布";
            var card = new DockPanel();
            var statusBadge = Pill(
                status,
                completed ? AccentGreen : AccentBlue,
                completed ? AccentGreenSoft : AccentBlueSoft);
            DockPanel.SetDock(statusBadge, Dock.Right);
            card.Children.Add(statusBadge);

            var left = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
            left.Children.Add(Pill($"{Local(row.StartAt):M/d HH:mm} – {Local(row.EndAt):M/d HH:mm}",
                InkSecondary, SurfaceSecondary, new Thickness(0, 0, 8, 0)));
            left.Children.Add(ActionButton(row.Title, async () =>
            {
                var editor = new SharedScheduleEditor();
                await editor.ConnectAsync(http, row.Id, zone);
                var panel = new StackPanel();
                panel.Children.Add(editor);
                if (IsVisible) Dialog("共享日程", panel).ShowDialog();
                await Render();
            }, "SmallGhostButton"));
            card.Children.Add(left);
            Body.Children.Add(CardRow(card));
        }

        var publishBtn = ActionButton("＋ 发布日程", () =>
        {
            var list = new ListBox
            {
                SelectionMode = SelectionMode.Multiple,
                ItemsSource = members,
                DisplayMemberPath = "DisplayName",
                MaxHeight = 140
            };
            var key = Guid.NewGuid().ToString();
            return TimeForm("发布共享日程", "", Today.AddDays(1).AddHours(9), Today.AddDays(1).AddHours(10),
                (title, startAt, endAt) =>
                {
                    var recipientIds = list.SelectedItems.Cast<Person>().Select(p => p.UserId).ToArray();
                    var scope = recipientIds.Length == 0 ? "ALL_MEMBERS" : "TARGETED_MEMBERS";
                    return api.Send<SharedRow>(HttpMethod.Post, route + "/schedules",
                        new { title, startAt, endAt, scope, recipientIds }, requestKey: key);
                }, ("接收人（可多选，留空发布给所有成员）", list));
        }, "PrimaryButton");
        publishBtn.Margin = new Thickness(0, 6, 0, 0);
        Line(publishBtn);
    }
}
