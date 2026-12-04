using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Parko.Data;

#nullable disable

namespace Parko.Migrations;

[DbContext(typeof(ParkoDbContext))]
[Migration("20261204190000_StoreTimestampsAsUtc")]
public partial class StoreTimestampsAsUtc : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            UPDATE [Cars]
            SET [EntryTime] = CONVERT(datetime2, ([EntryTime] AT TIME ZONE 'FLE Standard Time') AT TIME ZONE 'UTC'),
                [ReleaseTime] = CONVERT(datetime2, ([ReleaseTime] AT TIME ZONE 'FLE Standard Time') AT TIME ZONE 'UTC'),
                [VipExitRequestedAt] = CONVERT(datetime2, ([VipExitRequestedAt] AT TIME ZONE 'FLE Standard Time') AT TIME ZONE 'UTC'),
                [VipBarrierOpenedAt] = CONVERT(datetime2, ([VipBarrierOpenedAt] AT TIME ZONE 'FLE Standard Time') AT TIME ZONE 'UTC'),
                [PaymentRequestedAt] = CONVERT(datetime2, ([PaymentRequestedAt] AT TIME ZONE 'FLE Standard Time') AT TIME ZONE 'UTC'),
                [PaymentApprovedAt] = CONVERT(datetime2, ([PaymentApprovedAt] AT TIME ZONE 'FLE Standard Time') AT TIME ZONE 'UTC'),
                [PaymentRejectedAt] = CONVERT(datetime2, ([PaymentRejectedAt] AT TIME ZONE 'FLE Standard Time') AT TIME ZONE 'UTC'),
                [PaymentCompletedAt] = CONVERT(datetime2, ([PaymentCompletedAt] AT TIME ZONE 'FLE Standard Time') AT TIME ZONE 'UTC'),
                [PaymentBarrierOpenedAt] = CONVERT(datetime2, ([PaymentBarrierOpenedAt] AT TIME ZONE 'FLE Standard Time') AT TIME ZONE 'UTC');

            UPDATE [CashRegisterShifts]
            SET [StartedAt] = CONVERT(datetime2, ([StartedAt] AT TIME ZONE 'FLE Standard Time') AT TIME ZONE 'UTC'),
                [ClosedAt] = CONVERT(datetime2, ([ClosedAt] AT TIME ZONE 'FLE Standard Time') AT TIME ZONE 'UTC');

            UPDATE [CashRegisterPayments]
            SET [PaidAt] = CONVERT(datetime2, ([PaidAt] AT TIME ZONE 'FLE Standard Time') AT TIME ZONE 'UTC');
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            UPDATE [Cars]
            SET [EntryTime] = CONVERT(datetime2, ([EntryTime] AT TIME ZONE 'UTC') AT TIME ZONE 'FLE Standard Time'),
                [ReleaseTime] = CONVERT(datetime2, ([ReleaseTime] AT TIME ZONE 'UTC') AT TIME ZONE 'FLE Standard Time'),
                [VipExitRequestedAt] = CONVERT(datetime2, ([VipExitRequestedAt] AT TIME ZONE 'UTC') AT TIME ZONE 'FLE Standard Time'),
                [VipBarrierOpenedAt] = CONVERT(datetime2, ([VipBarrierOpenedAt] AT TIME ZONE 'UTC') AT TIME ZONE 'FLE Standard Time'),
                [PaymentRequestedAt] = CONVERT(datetime2, ([PaymentRequestedAt] AT TIME ZONE 'UTC') AT TIME ZONE 'FLE Standard Time'),
                [PaymentApprovedAt] = CONVERT(datetime2, ([PaymentApprovedAt] AT TIME ZONE 'UTC') AT TIME ZONE 'FLE Standard Time'),
                [PaymentRejectedAt] = CONVERT(datetime2, ([PaymentRejectedAt] AT TIME ZONE 'UTC') AT TIME ZONE 'FLE Standard Time'),
                [PaymentCompletedAt] = CONVERT(datetime2, ([PaymentCompletedAt] AT TIME ZONE 'UTC') AT TIME ZONE 'FLE Standard Time'),
                [PaymentBarrierOpenedAt] = CONVERT(datetime2, ([PaymentBarrierOpenedAt] AT TIME ZONE 'UTC') AT TIME ZONE 'FLE Standard Time');

            UPDATE [CashRegisterShifts]
            SET [StartedAt] = CONVERT(datetime2, ([StartedAt] AT TIME ZONE 'UTC') AT TIME ZONE 'FLE Standard Time'),
                [ClosedAt] = CONVERT(datetime2, ([ClosedAt] AT TIME ZONE 'UTC') AT TIME ZONE 'FLE Standard Time');

            UPDATE [CashRegisterPayments]
            SET [PaidAt] = CONVERT(datetime2, ([PaidAt] AT TIME ZONE 'UTC') AT TIME ZONE 'FLE Standard Time');
            """);
    }
}
