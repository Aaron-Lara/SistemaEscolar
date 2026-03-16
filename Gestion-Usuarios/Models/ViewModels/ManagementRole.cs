using System.ComponentModel.DataAnnotations;

namespace Gestion_Usuarios.Models.ViewModels
{
    public class ManagementRole
    {
        [Key]
        public int management_role_ID { get; set; }
        public string management_role_Name { get; set; }
        public string management_role_Description { get; set; }
        public bool management_role_Status { get; set; }
        public DateTime management_role_CreatedDate { get; set; }
    }
}