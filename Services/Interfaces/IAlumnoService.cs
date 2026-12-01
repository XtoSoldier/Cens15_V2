using CENS15_V2.Models.DTOs.AlumnosDTOs;

namespace CENS15_V2.Services.Interfaces
{
    public interface IAlumnoService
    {
        Task<IEnumerable<AlumnoDto>> GetAllAsync(bool includeDeleted = false, string? search = null, int? cursoId = null, int? anio = null);
        Task<AlumnoDto?> GetByIdAsync(int id);
        Task<bool> DniExistsAsync(string dni);
        Task<AlumnoDto> CreateAsync(CreateAlumnoRequest request);
        Task<bool> UpdateAsync(int id, UpdateAlumnoRequest request);
        Task<AlumnoDeletionInfoDto?> GetDeletionInfoAsync(int id);
        Task<AlumnoPermanentDeletionInfoDto?> GetPermanentDeletionInfoAsync(int id);
        Task<bool> DeletePermanentlyAsync(int id);
        Task<bool> DeleteAsync(int id);
        Task<bool> RestoreAsync(int id);
    }
}
