using CENS15_V2.Models.DTOs.CalificacionesDTOs;
using CENS15_V2.Security;
using CENS15_V2.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace CENS15_V2.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [TypeFilter(typeof(AcademicAccessFilter))]
    public class CalificacionesController : ControllerBase
    {
        private readonly ICalificacionService _service;

        public CalificacionesController(ICalificacionService service)
        {
            _service = service;
        }

        [HttpPost]
        [Authorize(Policy = ResponsibilityPolicies.CalificacionesCrear)]
        public async Task<IActionResult> Post(CreateCalificacionRequest request)
        {
            try
            {
                if (!await CanCalificarAsync(request.CursadaMateriaId))
                {
                    return StatusCode(403, "El docente no está activo para calificar esta materia.");
                }

                var created = await _service.CreateAsync(request);
                return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(ex.Message);
            }
        }

        [HttpPut("{id:int}")]
        [Authorize(Policy = ResponsibilityPolicies.CalificacionesEditar)]
        public async Task<IActionResult> Put(int id, UpdateCalificacionRequest request)
        {
            try
            {
                var existing = await _service.GetByIdAsync(id);
                if (existing == null)
                    return NotFound();

                if (!await CanCalificarAsync(existing.CursadaMateriaId))
                    return StatusCode(403, "El docente no esta activo para calificar esta materia.");

                if (!await CanCalificarAsync(request.CursadaMateriaId))
                {
                    return StatusCode(403, "El docente no está activo para calificar esta materia.");
                }

                var ok = await _service.UpdateAsync(id, request);
                return ok ? NoContent() : NotFound();
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(ex.Message);
            }
        }

        [HttpGet("{id:int}")]
        [Authorize(Policy = ResponsibilityPolicies.CalificacionesConsultar)]
        public async Task<IActionResult> GetById(int id)
        {
            var item = await _service.GetByIdAsync(id);
            return item == null ? NotFound() : Ok(item);
        }

        [HttpGet("/api/cursadas-materias/{cursadaMateriaId:int}/calificacion")]
        [Authorize(Policy = ResponsibilityPolicies.CalificacionesConsultar)]
        public async Task<IActionResult> GetByCursadaMateria(int cursadaMateriaId)
        {
            var item = await _service.GetByCursadaMateriaIdAsync(cursadaMateriaId);
            return item == null ? NotFound() : Ok(item);
        }

        private async Task<bool> CanCalificarAsync(int cursadaMateriaId)
        {
            if (!ResponsibilityPolicies.TryGetUserId(User, out var userId)) return false;
            if (ResponsibilityPolicies.CanCalificarTodos(User)) return true;
            if (ResponsibilityPolicies.IsPreceptor(User)) return false;
            return await _service.CanUserCalificarCursadaAsync(userId, cursadaMateriaId);
        }
    }
}
