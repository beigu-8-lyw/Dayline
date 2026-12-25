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
        }));
        Section("成员邀请");
        if (invitations.Length == 0) Line(Text("没有待处理的邀请", "#818996"));
        foreach (var invitation in invitations)
        {
            var path = $"invitations/{invitation.Id}";
            Line(Text($"{invitation.InviterDisplayName} 邀请你加入「{invitation.ProjectTitle}」"),
                ActionButton("接受", async () =>
                {
                    await api.Send<object>(HttpMethod.Put, path + "/acceptance");
                    team = invitation.ProjectId;
                    await Render();
                }),
                ActionButton("拒绝", async () =>
                {
                    if (!Confirm($"拒绝加入「{invitation.ProjectTitle}」？")) return;
                    await api.Send<object>(HttpMethod.Put, path + "/decline");
                    await Render();
                }));
        }
        if (projects.Length == 0) return;
        var selected = projects.FirstOrDefault(p => p.Id == team) ?? projects[0];
        team = selected.Id;
        Section("我的共享项目");
        var tabs = new WrapPanel();
        foreach (var p in projects)
        {
            var button = ActionButton(p.Title, () => { team = p.Id; return Render(); });
            if (team == p.Id) button.Background = Ink("#E6F0FE");
            tabs.Children.Add(button);
        }
        Body.Children.Add(tabs);
        var route = $"{Teams}/{team}";
        var members = await Items<Person>(route + "/members");
        Section($"项目成员  ·  {members.Length}");
        foreach (var member in members)
            Line(Text(member.DisplayName + (member.UserId == user ? "（我）" : "")),
                Text(member.Role == "INITIATOR" ? "    发起人" : "    成员", "#778391", 12));
        Line(ActionButton("＋ 邀请成员", () =>
        {
            var login = new TextBox { MaxLength = 32 };
            return Form("邀请成员", () => api.Send<object>(HttpMethod.Post, route + "/invitations",
                new { inviteeLoginName = login.Text.Trim() }), ("对方的登录名", login));
        }));
        Section("共享日程");
        var schedules = await Items<SharedRow>(route + "/schedules");
        foreach (var row in schedules)
        {
            var status = row.Status == "COMPLETED" ? "已完成" : "已发布";
            Line(Text($"{Local(row.StartAt):M/d HH:mm} – {Local(row.EndAt):M/d HH:mm}", "#697482", 13),
                ActionButton(row.Title, async () =>
                {
                    var editor = new SharedScheduleEditor();
                    await editor.ConnectAsync(http, row.Id, zone);
                    var panel = new StackPanel();
                    panel.Children.Add(editor);
                    if (IsVisible) Dialog("共享日程", panel).ShowDialog();
                    await Render();
                }), Text(status, "#828A95", 12));
        }
        Line(ActionButton("＋ 发布日程", () =>
        {
            var list = new ListBox { SelectionMode = SelectionMode.Multiple, ItemsSource = members,
                DisplayMemberPath = "DisplayName", MaxHeight = 130 };
            var key = Guid.NewGuid().ToString();
            return TimeForm("发布共享日程", "", Today.AddDays(1).AddHours(9), Today.AddDays(1).AddHours(10),
                (title, startAt, endAt) =>
                {
                    var recipientIds = list.SelectedItems.Cast<Person>().Select(p => p.UserId).ToArray();
                    var scope = recipientIds.Length == 0 ? "ALL_MEMBERS" : "TARGETED_MEMBERS";
                    return api.Send<SharedRow>(HttpMethod.Post, route + "/schedules",
                        new { title, startAt, endAt, scope, recipientIds }, requestKey: key);
                }, ("接收人（可多选，留空发布给所有成员）", list));
        }));
    }
}
