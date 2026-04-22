using Microsoft.EntityFrameworkCore;
using TechMove.GLMS.Data;
using TechMove.GLMS.Interfaces;
using TechMove.GLMS.Models;

namespace TechMove.GLMS.Repositories;

public class ServiceRequestRepository : IServiceRequestRepository
{
    private readonly ApplicationDbContext _context;

    public ServiceRequestRepository(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IEnumerable<ServiceRequest>> GetAllAsync()
        => await _context.ServiceRequests
            .Include(sr => sr.Contract)
                .ThenInclude(c => c.Client)
            .OrderByDescending(sr => sr.Id)
            .ToListAsync();

    public async Task<IEnumerable<ServiceRequest>> GetByContractIdAsync(int contractId)
    {
        return await _context.ServiceRequests
            .Where(sr => sr.ContractId == contractId)
            .ToListAsync();
    }

    public async Task AddAsync(ServiceRequest serviceRequest)
    {
        await _context.ServiceRequests.AddAsync(serviceRequest);
        await _context.SaveChangesAsync();
    }
}
