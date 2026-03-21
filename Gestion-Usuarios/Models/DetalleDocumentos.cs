using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

//TRAMITES
namespace Gestion_Usuarios.Models
{
    [Table("CE_TramitesDetalleDocumentos", Schema = "dbo")]
    public class DetalleDocumentos
    {
        [Key]
        public int id_detalle_doc { get; set; }

        public int id_solicitud { get; set; }

        public int id_requisito { get; set; }

        public string estatus_documento { get; set; } = "Pendiente";

        public string? motivo_rechazo { get; set; }

        public DateTime? fecha_validacion { get; set; }

        public string? nombre_archivo_fisico { get; set; }

        [ForeignKey("id_solicitud")]
        public virtual Solicitud? Solicitud { get; set; }

        [ForeignKey("id_requisito")]
        public virtual Requisito_Tramite? Requisito { get; set; }
    }
}