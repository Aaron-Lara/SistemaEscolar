using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

//TRAMITES
namespace Gestion_Usuarios.Models
{
    [Table("CE_TramitesRequisitos", Schema = "dbo")]
    public class Requisito_Tramite
    {
        [Key]
        public int id_requisito { get; set; }

        public int id_tramite { get; set; }

        public string nombre_documento { get; set; } = "";

        [ForeignKey("id_tramite")]
        public virtual Cat_Tramites? Categoria { get; set; }
    }
}