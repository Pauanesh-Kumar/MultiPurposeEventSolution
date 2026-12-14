using App.Domain.Entities;
using App.Domain.Interfaces.Repositories;
using App.Domain.Interfaces.Services;
using App.Domain.UseCases.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace App.Domain.UseCases.User
{
    public class RegisterUserUseCase
    {
        private readonly IUserRepository _userRepository;
        private readonly IPasswordService _passwordService;

        public RegisterUserUseCase(IUserRepository userRepository, IPasswordService passwordService)
        {

            _userRepository = userRepository;
            _passwordService = passwordService;
        }
        public async Task<bool> RegisterUserAsync(UserDomain userDomain)
        {
            if (string.IsNullOrEmpty(userDomain.Email))
                throw new ArgumentException("Email is required.");
            var existingUser = await _userRepository.GetUserByEmailAsync(userDomain.Email);
            if (existingUser != null)
                throw new InvalidOperationException("User already registered. Please check the Email!");

            if (userDomain.UserRoles == null || userDomain.UserRoles.Count != 1 ||
                !string.Equals(userDomain.UserRoles[0], nameof(RoleEnum.User), StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Public registration only permits the User role.");

            userDomain.UserRoles = new List<string> { nameof(RoleEnum.User) };
            int rowsInserted = await _userRepository.AddUserAsync(userDomain);

            return rowsInserted > 0;
        }
    }
}
