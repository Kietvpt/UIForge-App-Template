using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using UIForge.API.Data;
using UIForge.Core.Entities;
using UIForge.Core.Services;

namespace UIForge.API.Modules.Logistics
{
    /// <summary>
    /// Seeder nghiệp vụ mẫu Logistics ERP cho App Demo (chạy đa CSDL: SQL Server / PostgreSQL / SQLite).
    /// </summary>
    public static class LogisticsSeeder
    {
        public static async Task SeedDefaultBranchAsync(IServiceProvider services, string? branch = null, CancellationToken ct = default)
        {
            var logger = services.GetService<ILogger<AppDbContext>>();
            try
            {
                var factory = services.GetRequiredService<TenantDbContextFactory>();
                await using var db = factory.CreateCustom<AppDbContext>(branch, opts => new AppDbContext(opts));
                await SeedAsync(db, ct);
            }
            catch (Exception ex)
            {
                logger?.LogWarning(ex, "[LogisticsSeeder] Skipped sample Logistics seed due to database unavailability.");
            }
        }

        public static async Task SeedAsync(AppDbContext db, CancellationToken ct = default)
        {
            var now = DateTime.UtcNow;

            var sampleMasterDatas = new (string Type, string Code, string Name, int SortOrder, string Desc)[]
            {
                ("CURRENCY", "USD", "Đô la Mỹ (USD)", 1, "Tiền tệ quốc tế"),
                ("CURRENCY", "VND", "Việt Nam Đồng (VNĐ)", 2, "Đồng Việt Nam"),
                ("UNIT", "CONT", "Container (Cont)", 1, "Đơn vị container chuẩn"),
                ("UNIT", "PALLET", "Pallet (PLT)", 2, "Đơn vị kiện pallet"),
                ("UNIT", "CARTON", "Carton (Thùng)", 3, "Đơn vị thùng carton"),
            };

            foreach (var item in sampleMasterDatas)
            {
                if (!await db.MasterDatas.AnyAsync(m => m.Type == item.Type && m.Code == item.Code, ct))
                {
                    db.MasterDatas.Add(new MasterData
                    {
                        Type = item.Type,
                        Code = item.Code,
                        Name = item.Name,
                        SortOrder = item.SortOrder,
                        Description = item.Desc,
                        Active = true,
                        CreatedDate = now,
                        CreatedBy = "system",
                    });
                }
            }

            var sampleRoles = new (string Code, string Name, string Desc)[]
            {
                ("Admin", "Quản trị hệ thống", "Quản trị viên toàn hệ thống"),
                ("System", "Hệ thống tự động", "Tài khoản tác vụ hệ thống nền"),
                ("Shipment", "Khai thác / Giao nhận", "Bộ phận quản lý lô hàng và vận đơn FCL/LCL"),
                ("Pricing", "Báo giá / Cước phí", "Bộ phận định giá và quản lý chi phí cước logistics"),
                ("SALES", "Kinh doanh (Sales)", "Bộ phận tiếp thị và bán cước"),
                ("SALESGROUP", "Nhóm Kinh doanh", "Trưởng nhóm và quản lý kinh doanh"),
                ("DOCS_CUSTOMS", "DOCS AND CUSTOMS", "Bộ phận chứng từ và thủ tục hải quan"),
                ("CS", "Chăm sóc khách hàng (CS)", "Bộ phận dịch vụ khách hàng"),
                ("TRUCKING", "Vận tải nội địa (Trucking)", "Điều phối xe tải và giao hàng nội địa"),
                ("OPS", "Hiện trường (Operations)", "Giao nhận tại cảng và kho bãi"),
                ("DEPUTY_GEN", "Deputy General", "Ban điều hành / Phó Tổng Giám Đốc"),
            };

            foreach (var r in sampleRoles)
            {
                if (!await db.Roles.AnyAsync(x => x.Code == r.Code, ct))
                {
                    db.Roles.Add(new Role
                    {
                        Code = r.Code,
                        Name = r.Name,
                        Description = r.Desc,
                        Active = true,
                        CreatedDate = now,
                        CreatedBy = "system",
                    });
                }
            }

            await db.SaveChangesAsync(ct);

            var defaultProject = await db.Projects.OrderBy(p => p.Id).FirstOrDefaultAsync(ct);
            if (defaultProject != null)
            {
                var shipmentsGroup = await db.Pages.FirstOrDefaultAsync(p => p.Route == "/shipments" || p.Name == "SHIPMENTS", ct);
                if (shipmentsGroup == null)
                {
                    shipmentsGroup = new Page
                    {
                        ProjectId = defaultProject.Id,
                        Name = "SHIPMENTS",
                        Title = "SHIPMENTS",
                        Route = "/shipments",
                        Icon = "Truck",
                        LayoutTemplateId = "sidebar-left",
                        Order = 10,
                        Code = "F_SHIPMENTS",
                        IsMenu = true,
                        IsGroup = true,
                        Active = true,
                        CreatedAt = now,
                        UpdatedAt = now,
                    };
                    db.Pages.Add(shipmentsGroup);
                    await db.SaveChangesAsync(ct);
                }

                var fclPage = await db.Pages.FirstOrDefaultAsync(p => p.Route == "/fcl-import" || p.Code == "F0013226", ct);
                if (fclPage == null)
                {
                    fclPage = new Page
                    {
                        ProjectId = defaultProject.Id,
                        ParentId = shipmentsGroup.Id,
                        Code = "F0013226",
                        Name = "FCL Import (Logistics ERP)",
                        Title = "FCL Import",
                        Route = "/fcl-import",
                        Icon = "Ship",
                        Order = 1,
                        IsMenu = true,
                        IsGroup = false,
                        Active = true,
                        EntityName = "Transaction",
                        Description = "Hệ thống quản lý lô hàng nhập FCL Logistics",
                        ScriptFile = "fclImport.bl.ts",
                        LayoutTemplateId = "sidebar-left",
                        LayoutConfigJson = "{\"direction\":\"column\",\"gap\":\"16px\",\"wrap\":\"nowrap\"}",
                        CreatedAt = now,
                        UpdatedAt = now,
                    };
                    db.Pages.Add(fclPage);
                    await db.SaveChangesAsync(ct);
                }
                else if (fclPage.ParentId == null)
                {
                    fclPage.ParentId = shipmentsGroup.Id;
                    fclPage.Order = 1;
                    await db.SaveChangesAsync(ct);
                }

                if (!await db.FeaturePolicies.AnyAsync(fp => fp.FeatureId == fclPage.Id, ct))
                {
                    var fullAccessCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                    {
                        "Dev", "Admin", "System", "Shipment", "DOCS_CUSTOMS"
                    };
                    var readOnlyCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                    {
                        "Pricing", "SALES", "SALESGROUP"
                    };

                    var roles = await db.Roles.Where(r => r.Active).ToListAsync(ct);
                    foreach (var role in roles)
                    {
                        if (fullAccessCodes.Contains(role.Code))
                        {
                            db.FeaturePolicies.Add(new FeaturePolicy
                            {
                                FeatureId = fclPage.Id,
                                FeatureCode = "F0013226",
                                EntityName = "Transaction",
                                RoleId = role.Id,
                                CanRead = true,
                                CanWrite = true,
                                CanWriteAll = true,
                                CanDelete = true,
                                CanDeleteAll = true,
                                CanDeactivate = true,
                                CanShare = true,
                                RecordId = 0,
                                Active = true,
                                Description = "Toàn quyền vận hành FCL Import",
                                CreatedDate = now,
                                CreatedBy = "system",
                            });
                        }
                        else if (readOnlyCodes.Contains(role.Code))
                        {
                            db.FeaturePolicies.Add(new FeaturePolicy
                            {
                                FeatureId = fclPage.Id,
                                FeatureCode = "F0013226",
                                EntityName = "Transaction",
                                RoleId = role.Id,
                                CanRead = true,
                                Active = true,
                                Description = "Chỉ xem tổng thể, sửa chi tiết theo Component/GridPolicy",
                                CreatedDate = now,
                                CreatedBy = "system",
                            });
                        }
                    }

                    await db.SaveChangesAsync(ct);
                }

                if (!await db.ComponentPolicies.AnyAsync(cp => cp.PageId == fclPage.Id, ct))
                {
                    var pricingRole = await db.Roles.FirstOrDefaultAsync(r => r.Code == "Pricing", ct);
                    if (pricingRole != null)
                    {
                        var pricingFields = new (string NodeId, string FieldName, string Desc)[]
                        {
                            ("fld_vendor", "VendorId", "Pricing: Nhập/chọn Nhà cung cấp"),
                            ("fld_pterm", "PTerm", "Pricing: Sửa Điều khoản thanh toán"),
                            ("fld_notes", "Notes", "Pricing: Nhập Ghi chú chi phí cước"),
                            ("fld_commodity", "Commodity", "Pricing: Cập nhật Tên hàng hóa"),
                            ("col_pol", "PolId", "Pricing: Chọn Cảng đi"),
                            ("col_pod", "PodId", "Pricing: Chọn Cảng đến"),
                            ("col_buyingRate", "BuyingRate", "Pricing: Nhập Giá mua cước (Buy Rate)"),
                            ("col_sellingRate", "SellingRate", "Pricing: Nhập Giá bán cước (Sell Rate)"),
                        };

                        foreach (var f in pricingFields)
                        {
                            db.ComponentPolicies.Add(new ComponentPolicy
                            {
                                PageId = fclPage.Id,
                                NodeId = f.NodeId,
                                FieldName = f.FieldName,
                                RoleId = pricingRole.Id,
                                CanRead = true,
                                CanWrite = true,
                                CanWriteAll = true,
                                Active = true,
                                Description = f.Desc,
                                CreatedDate = now,
                                CreatedBy = "system",
                            });
                        }

                        await db.SaveChangesAsync(ct);
                    }
                }
            }
        }
    }
}
