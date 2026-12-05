
using Carreer_manager.Enums;
using Carreer_manager.Models;

namespace Carreer_manager.Data.Repositories.Contracts;

public interface IDataAuditTicketRepository
{
    DataAuditTicket? GetById(Guid id);

    IReadOnlyList<DataAuditTicket> GetByStatus(TicketStatus status);

    void Add(DataAuditTicket ticket);

    void Update(DataAuditTicket ticket);
}
