using AutoMapper;
using CENS15_V2.Data;
using CENS15_V2.Models;
using CENS15_V2.Models.DTOs.InscripcionesDTOs;
using CENS15_V2.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace CENS15_V2.Services
{
    public class InscripcionService : IInscripcionService
    {
        private readonly AppDbContext _context;
        private readonly IMapper _mapper;

        public InscripcionService(AppDbContext context, IMapper mapper)
        {
            _context = context;
            _mapper = mapper;
        }

        public async Task<InscripcionDto> CreateAsync(CreateInscripcionRequest request)
        {
            var curso = await ValidateAndGetCursoAsync(request);

            var inscripcion = new Inscripcion
            {
                AlumnoId = request.AlumnoId,
                CursoId = request.CursoId,
                Anio = request.Anio,
                FechaInscripcion = DateTime.UtcNow,
                Estado = EstadoInscripcion.Activa
            };

            _context.Inscripciones.Add(inscripcion);
            await _context.SaveChangesAsync();

            await EnsureCursadasMateriasAsync(inscripcion.Id, curso.Id);

            var created = await QueryInscripciones()
                .AsNoTracking()
                .FirstAsync(i => i.Id == inscripcion.Id);

            return _mapper.Map<InscripcionDto>(created);
        }

        public async Task<InscripcionDto?> GetByIdAsync(int id)
        {
            var inscripcion = await QueryInscripciones()
                .AsNoTracking()
                .FirstOrDefaultAsync(i => i.Id == id);

            return inscripcion == null ? null : _mapper.Map<InscripcionDto>(inscripcion);
        }

        public async Task<IEnumerable<InscripcionDto>> GetByAlumnoIdAsync(int alumnoId)
        {
            var inscripciones = await QueryInscripciones()
                .AsNoTracking()
                .Where(i => i.AlumnoId == alumnoId)
                .OrderByDescending(i => i.Anio)
                .ThenBy(i => i.Curso.CursoNombre)
                .ToListAsync();

            return _mapper.Map<IEnumerable<InscripcionDto>>(inscripciones);
        }

        public async Task<IEnumerable<InscripcionDto>> GetByCursoIdAsync(int cursoId, int? anio)
        {
            var query = QueryInscripciones()
                .AsNoTracking()
                .Where(i => i.CursoId == cursoId);

            if (anio.HasValue)
            {
                query = query.Where(i => i.Anio == anio.Value);
            }

            var inscripciones = await query
                .OrderBy(i => i.Anio)
                .ThenBy(i => i.Alumno.Apellidos)
                .ThenBy(i => i.Alumno.Nombres)
                .ToListAsync();

            return _mapper.Map<IEnumerable<InscripcionDto>>(inscripciones);
        }


        public async Task<bool> UpdateAsync(int id, UpdateInscripcionRequest request)
        {
            var inscripcion = await _context.Inscripciones.FirstOrDefaultAsync(i => i.Id == id);
            if (inscripcion == null)
            {
                return false;
            }

            await ValidateAndGetCursoAsync(request, id);

            var cursoChanged = inscripcion.CursoId != request.CursoId;

            if (cursoChanged)
            {
                await RemoveCursadasSinCalificacionesAsync(inscripcion.Id);
            }

            inscripcion.AlumnoId = request.AlumnoId;
            inscripcion.CursoId = request.CursoId;
            inscripcion.Anio = request.Anio;

            await _context.SaveChangesAsync();

            if (cursoChanged)
            {
                await EnsureCursadasMateriasAsync(inscripcion.Id, request.CursoId);
            }

            return true;
        }

        public async Task<bool> AnularAsync(int id)
        {
            var inscripcion = await _context.Inscripciones.FirstOrDefaultAsync(i => i.Id == id);
            if (inscripcion == null)
            {
                return false;
            }

            inscripcion.Estado = EstadoInscripcion.Anulada;
            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<bool> UpdateEstadoAsync(int id, EstadoInscripcion estado)
        {
            if (!Enum.IsDefined(typeof(EstadoInscripcion), estado))
            {
                throw new InvalidOperationException("El estado de inscripción es inválido.");
            }

            var inscripcion = await _context.Inscripciones.FirstOrDefaultAsync(i => i.Id == id);
            if (inscripcion == null)
            {
                return false;
            }

            inscripcion.Estado = estado;
            await _context.SaveChangesAsync();
            return true;
        }

        private IQueryable<Inscripcion> QueryInscripciones()
        {
            return _context.Inscripciones
                .Include(i => i.Alumno)
                .Include(i => i.Curso);
        }

        private Task<Curso> ValidateAndGetCursoAsync(UpdateInscripcionRequest request, int? id = null)
        {
            return ValidateAndGetCursoAsync(new CreateInscripcionRequest
            {
                AlumnoId = request.AlumnoId,
                CursoId = request.CursoId,
                Anio = request.Anio
            }, id);
        }

        private async Task<Curso> ValidateAndGetCursoAsync(CreateInscripcionRequest request, int? id = null)
        {
            if (request.Anio < 1900 || request.Anio > 3000)
            {
                throw new InvalidOperationException("El año de inscripción es inválido.");
            }

            var alumnoExists = await _context.Alumnos.AnyAsync(a => a.Id == request.AlumnoId);
            if (!alumnoExists)
            {
                throw new InvalidOperationException("El alumno indicado no existe.");
            }

            var curso = await _context.Cursos.FirstOrDefaultAsync(c => c.Id == request.CursoId);
            if (curso == null)
            {
                throw new InvalidOperationException("El curso indicado no existe.");
            }

            var duplicate = await _context.Inscripciones.AnyAsync(i =>
                (!id.HasValue || i.Id != id.Value)
                && i.AlumnoId == request.AlumnoId
                && i.CursoId == request.CursoId
                && i.Anio == request.Anio);

            if (duplicate)
            {
                throw new InvalidOperationException("Ya existe una inscripción para el mismo alumno, curso y año.");
            }

            return curso;
        }

        private async Task EnsureCursadasMateriasAsync(int inscripcionId, int cursoId)
        {
            var materias = await _context.Materias
                .AsNoTracking()
                .Where(m => m.CursoId == cursoId)
                .Select(m => new { m.Id, m.Nombre })
                .ToListAsync();

            if (materias.Count == 0)
            {
                return;
            }

            var materiasCursadas = await _context.CursadasMaterias
                .Where(cm => cm.InscripcionId == inscripcionId)
                .Select(cm => cm.MateriaId)
                .ToListAsync();

            var materiasCursadasSet = materiasCursadas.ToHashSet();
            var cursadasNuevas = materias
                .Where(m => !materiasCursadasSet.Contains(m.Id))
                .Select(m => new CursadaMateria
                {
                    InscripcionId = inscripcionId,
                    MateriaId = m.Id,
                    MateriaNombre = m.Nombre
                })
                .ToList();

            if (cursadasNuevas.Count == 0)
            {
                return;
            }

            _context.CursadasMaterias.AddRange(cursadasNuevas);
            await _context.SaveChangesAsync();
        }

        public async Task<bool> DeleteAsync(int id)
        {
            var relational = _context.Database.IsRelational();
            if (relational && !_context.Database.IsNpgsql()) throw new DeletionConflictException();
            await using var transaction = relational
                ? await _context.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable) : null;
            try
            {
                if (relational)
                {
                    var locked = await _context.Inscripciones.FromSqlInterpolated($"SELECT * FROM \"Inscripciones\" WHERE \"Id\" = {id} FOR UPDATE")
                        .IgnoreQueryFilters().AsNoTracking().ToListAsync();
                    if (locked.Count == 0) return false;
                }
                if (!await _context.Inscripciones.IgnoreQueryFilters().AnyAsync(i => i.Id == id)) return false;
                if (!PermanentDeletionGuard.HasKnownReferences(_context))
                    throw new DeletionConflictException();
                // Lock children too: a concurrent grade must never be removed by cascading deletion.
                var cursadas = relational
                    ? await _context.CursadasMaterias.FromSqlInterpolated($"SELECT * FROM \"CursadasMaterias\" WHERE \"InscripcionId\" = {id} FOR UPDATE")
                        .IgnoreQueryFilters().AsNoTracking().ToListAsync()
                    : await _context.CursadasMaterias.IgnoreQueryFilters().Where(c => c.InscripcionId == id).ToListAsync();
                if (await _context.Calificaciones.IgnoreQueryFilters().AnyAsync(c => c.CursadaMateria.InscripcionId == id))
                    throw new DeletionConflictException("No se puede eliminar esta inscripcion porque tiene calificaciones registradas. No se elimino ningun dato.");
                if (relational)
                {
                    var removed = await _context.CursadasMaterias.IgnoreQueryFilters().Where(c => c.InscripcionId == id &&
                        !_context.Calificaciones.IgnoreQueryFilters().Any(n => n.CursadaMateriaId == c.Id)).ExecuteDeleteAsync();
                    if (removed != cursadas.Count) throw new DeletionConflictException();
                    var deleted = await _context.Inscripciones.IgnoreQueryFilters().Where(i => i.Id == id &&
                        !_context.CursadasMaterias.IgnoreQueryFilters().Any(c => c.InscripcionId == i.Id)).ExecuteDeleteAsync();
                    if (deleted != 1) throw new DeletionConflictException();
                    await transaction!.CommitAsync();
                }
                else
                {
                    var inscripcion = await _context.Inscripciones.IgnoreQueryFilters().SingleAsync(i => i.Id == id);
                    _context.CursadasMaterias.RemoveRange(cursadas);
                    _context.Inscripciones.Remove(inscripcion);
                    await _context.SaveChangesAsync();
                }
                return true;
            }
            catch (Exception ex) when (PermanentDeletionGuard.IsConflict(ex))
            {
                throw new DeletionConflictException("No se pudo eliminar la inscripcion por dependencias o cambios concurrentes. Actualiza el historial y vuelve a intentar. No se elimino ningun dato.");
            }
        }

        private async Task RemoveCursadasSinCalificacionesAsync(int inscripcionId)
        {
            var cursadas = await _context.CursadasMaterias
                .Include(cm => cm.Calificacion)
                .Where(cm => cm.InscripcionId == inscripcionId)
                .ToListAsync();

            if (cursadas.Any(cm => cm.Calificacion != null))
            {
                throw new InvalidOperationException("No se puede cambiar el curso de una inscripción con calificaciones cargadas. Corresponde reinscribir al alumno.");
            }

            _context.CursadasMaterias.RemoveRange(cursadas);
        }
    }
}
