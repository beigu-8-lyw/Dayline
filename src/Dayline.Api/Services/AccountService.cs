using Dayline.Api.Common;
using Dayline.Api.Contracts;
using Dayline.Domain.Entities;
using Dayline.Domain.Services;
using Dayline.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Dayline.Api.Services;


public sealed class RegisterService
{
    private readonly DbContext _db;
    private readonly TimeProvider _clock;
    
    public RegisterService(DbContext db,TimeProvider clock) => (_db, _clock) = (db, clock);
    public async Task<IResult> RegisterAsync(RegisterRequest req, CancellationToken ct)
    {
        var account = (req.Email ?? string.Empty).Trim();//去掉首尾空格 
        if (account.Length == 0 || account.Length > 100)
            return ApiErrors.Validation("账号必填，且长度不能超过 100 字符。", "account");
        var password = req.Password ?? string.Empty;
        if (password.Length < 8 || password.Length > 128)
            return ApiErrors.Validation("密码长度需在 8 到 128 位之间。", "password");
        var displayName = string.IsNullOrWhiteSpace(req.DisplayName)
            ? account
            : req.DisplayName.Trim();
        if (displayName.Length > 100)
            return ApiErrors.Validation("显示名不能超过 100 字符。", "displayName");
        var exists = await _db.LocalCredentials
            .AsNoTracking()
            .AnyAsync(c => c.NormalizedAccount == normalized, ct);
        if (exists)
            return ApiErrors.Conflict("该账号已被注册。", "ACCOUNT_EXISTS");
    }

}













public sealed class LoginService
{
    private readonly DbContext _context;
    private readonly TimeProvider _clock;
    
    public LoginService(DbContext context,TimeProvider clock) => (_context, _clock) = (context, clock);
    public async Task<IResult> Login(LoginRequest request)
    {
        
    }

}