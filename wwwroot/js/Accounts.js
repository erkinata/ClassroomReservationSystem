$(document).ready(function () {
    
     // Create User Modal
     $('#createUserModal').on('show.bs.modal', function () {
     // First reset the entire form
     $('#createUserForm')[0].reset();
    
    // Clear validation feedback
        $('.invalid-feedback').text('');
        $('.is-invalid').removeClass('is-invalid');
        $('#createUserError').addClass('d-none').text('');
    
        // Force clear values and add autocomplete="off" attribute
        setTimeout(function() {
        $('#createName').val('').attr('autocomplete', 'new-name');
        $('#createEmail').val('').attr('autocomplete', 'new-email');
        $('#createPassword').val('').attr('autocomplete', 'new-password');
    }, 200);
});


    // Edit User Modal
    $('.edit-user').click(function () {
        var userId = $(this).data('id');
        
        // Clear validation feedback
        $('.invalid-feedback').text('');
        $('.is-invalid').removeClass('is-invalid');
        $('#editUserError').addClass('d-none').text('');

        // Get user details via AJAX
        $.ajax({
            url: '?handler=UserDetails',
            type: 'GET',
            data: { id: userId },
            success: function (response) {
                if (response.success) {
                    $('#editUserId').val(response.user.id);
                    $('#editName').val(response.user.name);
                    $('#editEmail').val(response.user.email);
                    $('#editPassword').val(''); // Clear password field
                    $('#editRole').val(response.user.roleId);
                } else {
                    alert(response.message);
                }
            },
            error: function () {
                alert('Failed to load user details. Please try again.');
            }
        });
    });

    // Save Create User
    $('#saveCreateUserBtn').click(function () {
        // Reset validation
        $('.invalid-feedback').text('');
        $('.is-invalid').removeClass('is-invalid');
        $('#createUserError').addClass('d-none').text('');

        // Validate form
        var isValid = true;
        
        if (!$('#createName').val().trim()) {
            $('#createName').addClass('is-invalid');
            $('#createNameFeedback').text('Name is required');
            isValid = false;
        }
        
        if (!$('#createEmail').val().trim()) {
            $('#createEmail').addClass('is-invalid');
            $('#createEmailFeedback').text('Email is required');
            isValid = false;
        } else if (!isValidEmail($('#createEmail').val().trim())) {
            $('#createEmail').addClass('is-invalid');
            $('#createEmailFeedback').text('Please enter a valid email address');
            isValid = false;
        }
        
        // Always require password for create
        if (!$('#createPassword').val().trim()) {
            $('#createPassword').addClass('is-invalid');
            $('#createPasswordFeedback').text('Password is required');
            isValid = false;
        } else if ($('#createPassword').val().length < 6) {
            $('#createPassword').addClass('is-invalid');
            $('#createPasswordFeedback').text('Password must be at least 6 characters');
            isValid = false;
        } else if (!containsDigit($('#createPassword').val())) {
            $('#createPassword').addClass('is-invalid');
            $('#createPasswordFeedback').text('Password must contain at least one digit');
            isValid = false;
        }
        
        if (!isValid) {
            return;
        }

        var formData = {
            Name: $('#createName').val().trim(),
            Email: $('#createEmail').val().trim(),
            Password: $('#createPassword').val(),
            RoleId: $('#createRole').val()
        };

        // Add antiforgery token
        var token = $('input[name="__RequestVerificationToken"]').val();
        
        $.ajax({
            url: '?handler=Create',
            type: 'POST',
            data: JSON.stringify(formData),
            contentType: 'application/json',
            headers: {
                'RequestVerificationToken': token
            },
            success: function (response) {
                if (response.success) {
                    window.location.reload();
                } else {
                    $('#createUserError').removeClass('d-none').text(response.message);
                    
                    // Display validation errors if any
                    if (response.errors) {
                        response.errors.forEach(function(error) {
                            $('#createUserError').append('<br>' + error);
                        });
                    }
                }
            },
            error: function () {
                $('#createUserError').removeClass('d-none').text('An error occurred. Please try again.');
            }
        });
    });

    // Save Edit User
    $('#saveEditUserBtn').click(function () {
        // Reset validation
        $('.invalid-feedback').text('');
        $('.is-invalid').removeClass('is-invalid');
        $('#editUserError').addClass('d-none').text('');

        // Validate form
        var isValid = true;
        
        if (!$('#editName').val().trim()) {
            $('#editName').addClass('is-invalid');
            $('#editNameFeedback').text('Name is required');
            isValid = false;
        }
        
        if (!$('#editEmail').val().trim()) {
            $('#editEmail').addClass('is-invalid');
            $('#editEmailFeedback').text('Email is required');
            isValid = false;
        } else if (!isValidEmail($('#editEmail').val().trim())) {
            $('#editEmail').addClass('is-invalid');
            $('#editEmailFeedback').text('Please enter a valid email address');
            isValid = false;
        }
        
        // Password validation only if provided (optional for edit)
        if ($('#editPassword').val().trim() !== '') {
            if ($('#editPassword').val().length < 6) {
                $('#editPassword').addClass('is-invalid');
                $('#editPasswordFeedback').text('Password must be at least 6 characters');
                isValid = false;
            } else if (!containsDigit($('#editPassword').val())) {
                $('#editPassword').addClass('is-invalid');
                $('#editPasswordFeedback').text('Password must contain at least one digit');
                isValid = false;
            }
        }
        
        if (!isValid) {
            return;
        }

        var formData = {
            UserId: $('#editUserId').val(),
            Name: $('#editName').val().trim(),
            Email: $('#editEmail').val().trim(),
            Password: $('#editPassword').val(),
            RoleId: $('#editRole').val()
        };

        // Add antiforgery token
        var token = $('input[name="__RequestVerificationToken"]').val();
        
        $.ajax({
            url: '?handler=Edit',
            type: 'POST',
            data: JSON.stringify(formData),
            contentType: 'application/json',
            headers: {
                'RequestVerificationToken': token
            },
            success: function (response) {
                if (response.success) {
                    window.location.reload();
                } else {
                    $('#editUserError').removeClass('d-none').text(response.message);
                    
                    // Display validation errors if any
                    if (response.errors) {
                        response.errors.forEach(function(error) {
                            $('#editUserError').append('<br>' + error);
                        });
                    }
                }
            },
            error: function () {
                $('#editUserError').removeClass('d-none').text('An error occurred. Please try again.');
            }
        });
    });

    // Delete User
    $('.delete-user').click(function () {
        var userId = $(this).data('id');
        var userName = $(this).data('name');
        
        $('#deleteUserId').val(userId);
        $('#deleteUserName').text(userName);
    });

    // Confirm Delete
$('#confirmDeleteBtn').click(function () {
    var userId = $('#deleteUserId').val();
    
    // Add antiforgery token
    var token = $('input[name="__RequestVerificationToken"]').val();
    
    $.ajax({
        url: '?handler=Delete',
        type: 'POST',
        data: JSON.stringify(userId),  // Just send the ID as a string, not an object
        contentType: 'application/json',
        headers: {
            'RequestVerificationToken': token
        },
        success: function (response) {
            if (response.success) {
                window.location.reload();
            } else {
                alert(response.message);
            }
        },
        error: function () {
            alert('Failed to delete user. Please try again.');
        }
    });
});
    // Utility functions
    function isValidEmail(email) {
        var re = /^[^\s@]+@[^\s@]+\.[^\s@]+$/;
        return re.test(email);
    }
    
    function containsDigit(str) {
        return /\d/.test(str);
    }
});