using Microsoft.EntityFrameworkCore;
using Gestion_Usuarios.Models;
using Gestion_Usuarios.Models.ViewModels;
using Gestion_Usuarios.Models.Tramites;

namespace Gestion_Usuarios.Models
{
    public class ContextDb : DbContext
    {
        public ContextDb(DbContextOptions<ContextDb> options) : base(options)
        {
        }

        public DbSet<ManagementUser> ManagementUsers { get; set; }
        public DbSet<ManagementRole> ManagementRoles { get; set; }
        public DbSet<Cat_Tramites> CE_TramitesCategoria { get; set; }
        public DbSet<Requisito_Tramite> CE_TramitesRequisitos { get; set; }
        public DbSet<Solicitud> CE_TramitesSolicitud { get; set; }
        public DbSet<DetalleDocumentos> CE_TramitesDetalleDocumentos { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<ManagementUser>().HasKey(u => u.management_user_ID);
            modelBuilder.Entity<DetalleSolicitudViewModel>().HasNoKey();
            modelBuilder.Entity<InfoAlumnoViewModel>().HasNoKey();
            modelBuilder.Entity<RequisitoRevisionViewModel>().HasNoKey();
            modelBuilder.Entity<RequisitoSolicitudViewModel>().HasNoKey();
            modelBuilder.Entity<TramiteResult>().HasNoKey();
            modelBuilder.Entity<ArchivoDescargaViewModel>().HasNoKey();

            modelBuilder.Entity<ManagementUser>().ToTable("management_user_table");
            modelBuilder.Entity<ManagementRole>().ToTable("management_role_table");
            modelBuilder.Entity<Cat_Tramites>().ToTable("CE_TramitesCategoria");
            modelBuilder.Entity<Requisito_Tramite>().ToTable("CE_TramitesRequisitos");
            modelBuilder.Entity<Solicitud>().ToTable("CE_TramitesSolicitud");
            modelBuilder.Entity<DetalleDocumentos>().ToTable("CE_TramitesDetalleDocumentos");
        }
    }
}