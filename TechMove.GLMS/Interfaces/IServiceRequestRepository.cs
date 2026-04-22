using TechMove.GLMS.Models;

namespace TechMove.GLMS.Interfaces;

public interface IServiceRequestRepository
{
    Task<IEnumerable<ServiceRequest>> GetAllAsync();
    Task<IEnumerable<ServiceRequest>> GetByContractIdAsync(int contractId);
    Task AddAsync(ServiceRequest serviceRequest);
}
