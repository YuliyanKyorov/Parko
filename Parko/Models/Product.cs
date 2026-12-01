using System.ComponentModel.DataAnnotations;

namespace Parko.Models
{
    [Serializable]
    public class Product
    {
        [Key]
        public int Id { get; set; }
        [Required]
        [StringLength(100)]
        public string Name { get; set; }
        [Range(0, 100000)]
        public decimal Price { get; set; }
    }
}